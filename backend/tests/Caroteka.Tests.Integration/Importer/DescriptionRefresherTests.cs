using Caroteka.Domain.Compendium;
using Caroteka.Importer;
using Caroteka.Importer.Descriptions;
using Caroteka.Tests.Integration.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Caroteka.Tests.Integration.Importer;

public class DescriptionRefresherTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rendering_right_after_an_import_changes_nothing()
    {
        await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);

        var report = await RunAsync(dryRun: false);

        report.HasFailures.ShouldBeFalse(report.Render(dryRun: false));
        foreach (var category in Enum.GetValues<CompendiumCategory>())
        {
            report[category].Updated.ShouldBe(0, category.ToString());
        }

        report[CompendiumCategory.Spell].Unchanged.ShouldBe(5);
    }

    [Fact]
    public async Task Rewrites_only_changed_official_descriptions_and_never_homebrew()
    {
        await FixtureImport.RunAsync(Database.ConnectionString, ImportScope.Full, _cancellationToken);
        var owner = Guid.NewGuid();
        await ExecuteAsync($"""
            UPDATE spells SET description_md = 'Stale' WHERE key = 'fireball|phb' AND language = 'en';
            UPDATE monsters SET description_md = NULL WHERE key = 'goblin|mm' AND language = 'en';
            INSERT INTO users (id, email, normalized_email, user_name, normalized_user_name, password_hash, security_stamp, created_at)
            VALUES ('{owner:D}', 'hb-{owner:N}@caroteka.test', 'hb-{owner:N}@caroteka.test', 'hb_{owner.ToString("N")[..12]}', 'hb_{owner.ToString("N")[..12]}', 'hash', gen_random_uuid(), now());
            INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json, description_md,
                level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                classes, damage_types, saving_throws, updated_at)
            VALUES (gen_random_uuid(), 'blast|hb:{owner:D}', 'en', 'Blast', 'HB', false, 'Homebrew', '{owner:D}', '{"{\"entries\": [\"Rendered differently.\"]}"}', 'Mine',
                1, 'Evocation', 'evocation', '1 action', 'Self', 'V', 'Instantaneous', false, false, '{"{}"}', '{"{}"}', '{"{}"}', now());
            """);

        var dryRun = await RunAsync(dryRun: true);

        dryRun[CompendiumCategory.Spell].Updated.ShouldBe(1);
        dryRun[CompendiumCategory.Monster].Updated.ShouldBe(1);
        (await DescriptionAsync("fireball|phb")).ShouldBe("Stale");

        var report = await RunAsync(dryRun: false);

        report[CompendiumCategory.Spell].Updated.ShouldBe(1);
        report[CompendiumCategory.Spell].Unchanged.ShouldBe(4);
        report[CompendiumCategory.Monster].Updated.ShouldBe(1);
        (await DescriptionAsync("fireball|phb")).ShouldStartWith("Test text about a burst.");
        (await DescriptionAsync($"blast|hb:{owner:D}")).ShouldBe("Mine");
        await using var db = FixtureImport.CreateDbContext(Database.ConnectionString);
        (await db.Monsters.AsNoTracking().SingleAsync(m => m.Key == "goblin|mm" && m.Language == "en", _cancellationToken))
            .DescriptionMd.ShouldNotBeNull();
    }

    private Task<DescriptionReport> RunAsync(bool dryRun) =>
        DescriptionRefresher.RunAsync(dryRun, () => FixtureImport.CreateDbContext(Database.ConnectionString), _cancellationToken);

    private async Task<string?> DescriptionAsync(string key)
    {
        await using var db = FixtureImport.CreateDbContext(Database.ConnectionString);
        return await db.Spells.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.Key == key && s.Language == "en")
            .Select(s => s.DescriptionMd)
            .SingleAsync(_cancellationToken);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(_cancellationToken);
    }
}
