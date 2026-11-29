using Caroteka.Domain.Compendium;
using Caroteka.Importer;
using Caroteka.Tests.Integration.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Caroteka.Tests.Integration.Importer;

public class ImporterTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Imports_fixture_in_both_languages()
    {
        var report = await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);

        report.HasFailures.ShouldBeFalse(report.Render(dryRun: false));
        report[CompendiumCategory.Monster].Imported.ShouldBe(14);
        report[CompendiumCategory.Spell].Imported.ShouldBe(5);

        await using var db = FixtureImport.CreateDbContext(Database.ConnectionString);
        var fireball = await db.Spells.AsNoTracking().SingleAsync(s => s.Key == "fireball|phb" && s.Language == "cs", _cancellationToken);
        fireball.Id.ShouldBe(CompendiumId.Create(CompendiumCategory.Spell, "fireball|phb", "cs"));
        fireball.SchoolToken.ShouldBe("evocation");
        fireball.IsSrd.ShouldBeFalse();
        (await db.Spells.AsNoTracking().SingleAsync(s => s.Key == "fireball|phb" && s.Language == "en", _cancellationToken)).IsSrd.ShouldBeTrue();
        (await db.Monsters.AsNoTracking().SingleAsync(m => m.Key == "elemental-spirit|mm", _cancellationToken)).ChallengeRating.ShouldBeNull();
    }

    [Fact]
    public async Task Second_run_changes_nothing()
    {
        await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);

        var report = await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);

        foreach (var category in Enum.GetValues<CompendiumCategory>())
        {
            report[category].Imported.ShouldBe(0, category.ToString());
            report[category].Updated.ShouldBe(0, category.ToString());
            report[category].MissingFromSource.ShouldBe(0, category.ToString());
        }

        report[CompendiumCategory.Monster].Unchanged.ShouldBe(14);
    }

    [Fact]
    public async Task Stores_markdown_descriptions_with_srd_safe_links()
    {
        var report = await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);

        report.HasFailures.ShouldBeFalse(report.Render(dryRun: false));
        await using var db = FixtureImport.CreateDbContext(Database.ConnectionString);
        var english = await db.Spells.AsNoTracking().SingleAsync(s => s.Key == "fireball|phb" && s.Language == "en", _cancellationToken);
        var acidArrow = CompendiumId.Create(CompendiumCategory.Spell, "acid-arrow|phb", "en");
        var goblin = CompendiumId.Create(CompendiumCategory.Monster, "goblin|mm", "en");

        // The SRD Fireball links to SRD records only; the non-SRD spell stays plain text.
        english.DescriptionMd.ShouldBe(
            $"Test text about a burst.\n\nUnlike [Acid Arrow](/spells/{acidArrow}) or detect testing, it scares [goblins](/monsters/{goblin}).");
        report.NonSrdReferences.ShouldContain("spell: detect testing|PHB");

        var czech = await db.Spells.AsNoTracking().SingleAsync(s => s.Key == "fireball|phb" && s.Language == "cs", _cancellationToken);
        czech.DescriptionMd.ShouldBe("Testovací text.");
        (await db.Books.AsNoTracking().Where(b => b.Language == "en").Select(b => b.DescriptionMd).ToListAsync(_cancellationToken))
            .ShouldAllBe(description => description == null);
    }

    [Fact]
    public async Task Stale_description_is_rewritten_by_the_next_import()
    {
        await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);
        await ExecuteAsync("UPDATE spells SET description_md = 'Stale' WHERE key = 'fireball|phb' AND language = 'en'");

        var report = await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);

        report[CompendiumCategory.Spell].Updated.ShouldBe(1);
        await using var db = FixtureImport.CreateDbContext(Database.ConnectionString);
        (await db.Spells.AsNoTracking().SingleAsync(s => s.Key == "fireball|phb" && s.Language == "en", _cancellationToken))
            .DescriptionMd.ShouldStartWith("Test text about a burst.");
    }

    [Fact]
    public async Task Changed_source_updates_record_and_keeps_id()
    {
        await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);
        await ExecuteAsync("UPDATE spells SET name = 'Stale', level = 9 WHERE key = 'fireball|phb' AND language = 'en'");

        var report = await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);

        report[CompendiumCategory.Spell].Updated.ShouldBe(1);
        await using var db = FixtureImport.CreateDbContext(Database.ConnectionString);
        var fireball = await db.Spells.AsNoTracking().SingleAsync(s => s.Key == "fireball|phb" && s.Language == "en", _cancellationToken);
        fireball.Name.ShouldBe("Fireball");
        fireball.Level.ShouldBe(3);
    }

    [Fact]
    public async Task Homebrew_and_records_missing_from_source_are_kept_and_reported()
    {
        var owner = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO users (id, email, normalized_email, user_name, normalized_user_name, password_hash, security_stamp, created_at)
            VALUES ('{owner:D}', 'hb-{owner:N}@caroteka.test', 'hb-{owner:N}@caroteka.test', 'hb_{owner.ToString("N")[..12]}', 'hb_{owner.ToString("N")[..12]}', 'hash', gen_random_uuid(), now());
            INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json,
                level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                classes, damage_types, saving_throws, updated_at)
            VALUES (gen_random_uuid(), 'fireball|hb:{owner:D}', 'en', 'My Fireball', 'HB', false, 'Homebrew', '{owner:D}', '{"{}"}',
                3, 'Evocation', 'evocation', '1 action', 'Self', 'V', 'Instantaneous', false, false, '{"{}"}', '{"{}"}', '{"{}"}', now());
            INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, data_json,
                level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                classes, damage_types, saving_throws)
            VALUES (gen_random_uuid(), 'retired-spell|phb', 'en', 'Retired', 'PHB', false, 'Full', '{"{}"}',
                1, 'Evocation', 'evocation', '1 action', 'Self', 'V', 'Instantaneous', false, false, '{"{}"}', '{"{}"}', '{"{}"}');
            """);

        var report = await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);

        report[CompendiumCategory.Spell].MissingFromSource.ShouldBe(1);
        await using var db = FixtureImport.CreateDbContext(Database.ConnectionString);
        (await db.Spells.IgnoreQueryFilters().CountAsync(s => s.OwnerUserId == owner, _cancellationToken)).ShouldBe(1);
        (await db.Spells.CountAsync(s => s.Key == "retired-spell|phb", _cancellationToken)).ShouldBe(1);
    }

    [Fact]
    public async Task Srd_scope_imports_only_srd_content()
    {
        var report = await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Srd, _cancellationToken);

        report.HasFailures.ShouldBeFalse(report.Render(dryRun: false));
        await using var db = FixtureImport.CreateDbContext(Database.ConnectionString);
        (await db.Spells.AllAsync(s => s.IsSrd, _cancellationToken)).ShouldBeTrue();
        (await db.Monsters.AllAsync(m => m.IsSrd, _cancellationToken)).ShouldBeTrue();
        (await db.Spells.CountAsync(s => s.Language == "cs", _cancellationToken)).ShouldBe(2);
        (await db.Books.CountAsync(_cancellationToken)).ShouldBe(0);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(_cancellationToken);
    }
}
