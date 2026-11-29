using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Compendium;
using Caroteka.Tests.Integration.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Caroteka.Tests.Integration.Compendium;

public class CompendiumSchemaTests(PostgresFixture database) : DatabaseTest(database)
{
    private static readonly string[] Tables =
    [
        "adventures", "backgrounds", "books", "classes", "conditions",
        "feats", "items", "monsters", "races", "spells",
    ];

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migration_installs_search_extensions_and_immutable_unaccent()
    {
        await using var connection = await OpenAsync();

        (await ScalarAsync<long>(connection, "SELECT count(*) FROM pg_extension WHERE extname IN ('unaccent', 'pg_trgm')")).ShouldBe(2);
        (await ScalarAsync<string>(connection, "SELECT public.immutable_unaccent('Ohnivá koule')")).ShouldBe("Ohniva koule");

        // Unaccenting first leaves only ASCII for lower(), which then folds case even under the C collation.
        (await ScalarAsync<string>(connection, "SELECT lower(public.immutable_unaccent('ČÁRY' COLLATE \"C\"))")).ShouldBe("cary");
        (await ScalarAsync<string>(connection,
            "SELECT provolatile::text FROM pg_proc WHERE oid = 'public.immutable_unaccent(text)'::regprocedure")).ShouldBe("i");
    }

    [Fact]
    public async Task Every_collection_has_trigram_indexes_on_both_names()
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT tablename, indexdef FROM pg_indexes WHERE schemaname = 'public' AND indexname LIKE '%\\_trgm'",
            connection);

        var indexes = new List<(string Table, string Definition)>();
        await using (var reader = await command.ExecuteReaderAsync(_cancellationToken))
        {
            while (await reader.ReadAsync(_cancellationToken))
            {
                indexes.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        indexes.Count.ShouldBe(Tables.Length * 2);
        indexes.Select(i => i.Table).Distinct().Order(StringComparer.Ordinal).ShouldBe(Tables);
        // pg_indexes omits the schema of objects visible on the search_path.
        indexes.ShouldAllBe(i => i.Definition.Contains("lower(immutable_unaccent(") && i.Definition.Contains("gin_trgm_ops"));
    }

    [Fact]
    public async Task Spell_round_trips_through_ef_core()
    {
        var spell = new Spell(
            new CompendiumEntryHeader(
                "fireball|phb", CompendiumLanguage.Czech, "Ohnivá koule", "Fireball", "PHB", 241,
                ContentOrigin.Srd, IsSrd: true, OwnerUserId: null, DataJson: """{"level":3}"""),
            level: 3,
            school: "Evokace",
            schoolToken: "evocation",
            castingTime: "1 akce",
            range: "150 stop",
            components: "V, P, S",
            duration: "Okamžité",
            isRitual: false,
            requiresConcentration: false,
            classes: ["wizard", "sorcerer"],
            classesDisplay: "Čaroděj, kouzelník",
            damageTypes: ["fire"]);
        spell.SetDescription("Bright **flame**.");

        await using (var db = CreateDbContext())
        {
            db.Spells.Add(spell);
            await db.SaveChangesAsync(_cancellationToken);
        }

        await using (var db = CreateDbContext())
        {
            var loaded = await db.Spells.AsNoTracking()
                .SingleAsync(s => s.Classes.Contains("wizard") && s.Language == CompendiumLanguage.Czech, _cancellationToken);

            loaded.Id.ShouldBe(CompendiumId.Create(CompendiumCategory.Spell, "fireball|phb", "cs"));
            loaded.Classes.ShouldBe(["sorcerer", "wizard"]);
            loaded.DamageTypes.ShouldBe(["fire"]);
            loaded.ContentOrigin.ShouldBe(ContentOrigin.Srd);
            loaded.DataJson.ShouldContain("\"level\": 3");
            loaded.DescriptionMd.ShouldBe("Bright **flame**.");
        }
    }

    [Fact]
    public async Task Every_collection_has_nullable_markdown_description_outside_the_search_view()
    {
        await using var connection = await OpenAsync();

        (await ScalarAsync<long>(connection, """
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema = 'public' AND column_name = 'description_md' AND data_type = 'text' AND is_nullable = 'YES'
              AND table_name IN ('adventures', 'backgrounds', 'books', 'classes', 'conditions', 'feats', 'items', 'monsters', 'races', 'spells')
            """)).ShouldBe(Tables.Length);
        (await ScalarAsync<long>(connection, """
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'compendium_search_index' AND column_name = 'description_md'
            """)).ShouldBe(0);
    }

    [Fact]
    public async Task Duplicate_key_and_language_violates_unique_index()
    {
        await using var connection = await OpenAsync();
        await InsertSpellAsync(connection, Guid.NewGuid(), "fireball|phb", "en", "Fireball");

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            InsertSpellAsync(connection, Guid.NewGuid(), "fireball|phb", "en", "Fireball"));

        exception.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        exception.ConstraintName.ShouldBe("ix_spells_key_language");
    }

    [Fact]
    public async Task Same_key_in_other_language_is_allowed()
    {
        await using var connection = await OpenAsync();
        await InsertSpellAsync(connection, Guid.NewGuid(), "fireball|phb", "en", "Fireball");
        await InsertSpellAsync(connection, Guid.NewGuid(), "fireball|phb", "cs", "Ohnivá koule");

        (await ScalarAsync<long>(connection, "SELECT count(*) FROM spells WHERE key = 'fireball|phb'")).ShouldBe(2);
    }

    [Theory]
    [InlineData("Full", true, false, "en", "ck_spells_srd_origin")]
    [InlineData("Homebrew", true, true, "en", "ck_spells_srd_origin")]
    [InlineData("Srd", false, false, "en", "ck_spells_srd_origin")]
    [InlineData("Homebrew", false, false, "en", "ck_spells_homebrew_owner")]
    [InlineData("Full", false, true, "en", "ck_spells_homebrew_owner")]
    [InlineData("Official", false, false, "en", "ck_spells_content_origin")]
    [InlineData("Srd", true, false, "de", "ck_spells_language")]
    public async Task Check_constraints_mirror_domain_invariants(
        string origin, bool isSrd, bool hasOwner, string language, string constraint)
    {
        await using var connection = await OpenAsync();
        Guid? owner = hasOwner ? Guid.NewGuid() : null;
        if (owner is { } ownerId)
        {
            await InsertUserAsync(connection, ownerId);
        }

        var key = owner is null ? "fireball|phb" : $"fireball|hb:{owner:D}";

        var exception = await Should.ThrowAsync<PostgresException>(() => InsertSpellAsync(
            connection, Guid.NewGuid(), key, language, "Fireball",
            origin: origin, isSrd: isSrd, ownerUserId: owner));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe(constraint);
    }

    [Fact]
    public async Task Homebrew_spell_requires_updated_at()
    {
        await using var connection = await OpenAsync();
        var owner = Guid.NewGuid();
        await InsertUserAsync(connection, owner);

        var exception = await Should.ThrowAsync<PostgresException>(() => InsertSpellAsync(
            connection, Guid.NewGuid(), $"fireball|hb:{owner:D}", "en", "Fireball",
            origin: "Homebrew", isSrd: false, ownerUserId: owner, omitUpdatedAt: true));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe("ck_spells_homebrew_updated_at");
    }

    [Fact]
    public async Task Official_content_cannot_use_homebrew_key()
    {
        await using var connection = await OpenAsync();

        var exception = await Should.ThrowAsync<PostgresException>(() => InsertSpellAsync(
            connection, Guid.NewGuid(), $"fireball|hb:{Guid.NewGuid():D}", "en", "Fireball", origin: "Full", isSrd: false));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe("ck_spells_homebrew_key");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Homebrew_key_must_belong_to_owner(bool ownKey)
    {
        await using var connection = await OpenAsync();
        var owner = Guid.NewGuid();
        await InsertUserAsync(connection, owner);
        var key = $"fireball|hb:{(ownKey ? owner : Guid.NewGuid()):D}";

        var insert = () => InsertSpellAsync(
            connection, Guid.NewGuid(), key, "en", "Fireball", origin: "Homebrew", isSrd: false, ownerUserId: owner);

        if (ownKey)
        {
            await insert();
            return;
        }

        var exception = await Should.ThrowAsync<PostgresException>(insert);
        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe("ck_spells_homebrew_key");
    }

    [Fact]
    public async Task Page_must_be_positive()
    {
        await using var connection = await OpenAsync();

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            InsertSpellAsync(connection, Guid.NewGuid(), "fireball|phb", "en", "Fireball", page: 0));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe("ck_spells_page");
    }

    [Theory]
    [InlineData(5, 1, "ck_adventures_level_order")]
    [InlineData(0, 4, "ck_adventures_min_level")]
    [InlineData(1, 21, "ck_adventures_max_level")]
    public async Task Adventure_levels_are_checked(int minLevel, int maxLevel, string constraint)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO adventures (id, key, language, name, source, is_srd, content_origin, data_json, code, min_level, max_level)
            VALUES (gen_random_uuid(), 'lmop|lmop', 'en', 'Lost Mine', 'LMoP', false, 'Full', '{}', 'LMoP', @min, @max)
            """,
            connection);
        command.Parameters.AddWithValue("min", minLevel);
        command.Parameters.AddWithValue("max", maxLevel);

        var exception = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync(_cancellationToken));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe(constraint);
    }

    [Theory]
    [InlineData("Vymítání")]
    [InlineData("Evocation")]
    [InlineData("")]
    public async Task Token_columns_reject_display_values(string token)
    {
        await using var connection = await OpenAsync();
        await InsertSpellAsync(connection, Guid.NewGuid(), "fireball|phb", "en", "Fireball");
        await using var command = new NpgsqlCommand("UPDATE spells SET school_token = @token", connection);
        command.Parameters.AddWithValue("token", token);

        var exception = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync(_cancellationToken));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe("ck_spells_school_token");
    }

    [Fact]
    public async Task Monster_without_challenge_rating_round_trips()
    {
        var monster = new Monster(
            new CompendiumEntryHeader("bigby's-hand|phb", CompendiumLanguage.English, "Bigby's Hand", null, "PHB", null,
                ContentOrigin.Full, IsSrd: false, OwnerUserId: null, DataJson: "{}"),
            "Large", "large", "Force", "force", "Unaligned", "unaligned", 20, 0, "—", "0 ft., fly 60 ft.",
            challengeRating: null, challengeRatingDisplay: null, new AbilityScores(26, 10, 20, 1, 10, 1));

        await using (var db = CreateDbContext())
        {
            db.Monsters.Add(monster);
            await db.SaveChangesAsync(_cancellationToken);
        }

        await using (var db = CreateDbContext())
        {
            var loaded = await db.Monsters.AsNoTracking().SingleAsync(_cancellationToken);
            loaded.ChallengeRating.ShouldBeNull();
            loaded.ChallengeRatingDisplay.ShouldBe(Monster.UnratedDisplay);
            loaded.TypeToken.ShouldBe("force");
        }
    }

    [Fact]
    public async Task Reformatted_json_is_not_reported_as_a_change()
    {
        var spell = new Spell(
            new CompendiumEntryHeader("fireball|phb", CompendiumLanguage.English, "Fireball", null, "PHB", 241,
                ContentOrigin.Srd, IsSrd: true, OwnerUserId: null, DataJson: """{"z":1,"a":{"b":[1,2]}}"""),
            3, "Evocation", "evocation", "1 action", "150 feet", "V, S, M", "Instantaneous", false, false);

        await using (var db = CreateDbContext())
        {
            db.Spells.Add(spell);
            await db.SaveChangesAsync(_cancellationToken);
        }

        await using (var db = CreateDbContext())
        {
            var loaded = await db.Spells.SingleAsync(_cancellationToken);
            loaded.DataJson.ShouldNotBe("""{"z":1,"a":{"b":[1,2]}}""");

            loaded.Update(
                new CompendiumEntryHeader("fireball|phb", CompendiumLanguage.English, "Fireball", null, "PHB", 241,
                    ContentOrigin.Srd, IsSrd: true, OwnerUserId: null, DataJson: """{"z":1,"a":{"b":[1,2]}}"""),
                3, "Evocation", "evocation", "1 action", "150 feet", "V, S, M", "Instantaneous", false, false);

            db.ChangeTracker.DetectChanges();
            db.Entry(loaded).State.ShouldBe(EntityState.Unchanged);
        }
    }

    [Theory]
    [InlineData("monsters", "ck_monsters_challenge_rating")]
    [InlineData("items", "ck_items_weight")]
    [InlineData("items", "ck_items_value_in_copper")]
    public async Task Numeric_ranges_have_check_constraints(string table, string constraint)
    {
        await using var connection = await OpenAsync();

        (await ScalarAsync<long>(connection,
            $"SELECT count(*) FROM pg_constraint WHERE contype = 'c' AND conrelid = 'public.{table}'::regclass AND conname = '{constraint}'"))
            .ShouldBe(1);
    }

    [Theory]
    [InlineData("ohniva koule")]
    [InlineData("OHNIVÁ")]
    [InlineData("niva ko")]
    public async Task Name_search_ignores_case_and_diacritics(string term)
    {
        await using var connection = await OpenAsync();
        await InsertSpellAsync(connection, Guid.NewGuid(), "fireball|phb", "cs", "Ohnivá koule", originalName: "Fireball");
        await InsertSpellAsync(connection, Guid.NewGuid(), "shield|phb", "cs", "Štít", originalName: "Shield");

        var names = await NamesAsync(connection,
            "SELECT name FROM spells WHERE lower(public.immutable_unaccent(name)) LIKE '%' || lower(public.immutable_unaccent(@term)) || '%'",
            new NpgsqlParameter("term", term));

        names.ShouldBe(["Ohnivá koule"]);
    }

    [Fact]
    public async Task Original_name_is_searchable()
    {
        await using var connection = await OpenAsync();
        await InsertSpellAsync(connection, Guid.NewGuid(), "fireball|phb", "cs", "Ohnivá koule", originalName: "Fireball");

        var names = await NamesAsync(connection,
            "SELECT name FROM spells WHERE lower(public.immutable_unaccent(original_name)) LIKE '%fireb%'");

        names.ShouldBe(["Ohnivá koule"]);
    }

    [Fact]
    public async Task Class_filter_uses_array_overlap()
    {
        await using var connection = await OpenAsync();
        await InsertSpellAsync(connection, Guid.NewGuid(), "fireball|phb", "en", "Fireball", classes: ["sorcerer", "wizard"]);
        await InsertSpellAsync(connection, Guid.NewGuid(), "cure-wounds|phb", "en", "Cure Wounds", classes: ["cleric"]);

        var names = await NamesAsync(connection, "SELECT name FROM spells WHERE classes && ARRAY['wizard']");

        names.ShouldBe(["Fireball"]);
    }

    [Theory]
    [InlineData("SELECT id FROM spells WHERE lower(public.immutable_unaccent(name)) LIKE '%ohniva koule%'", "ix_spells_name_trgm")]
    [InlineData("SELECT id FROM spells WHERE lower(public.immutable_unaccent(original_name)) LIKE '%fireball%'", "ix_spells_original_name_trgm")]
    [InlineData("SELECT id FROM spells WHERE classes && ARRAY['wizard']", "ix_spells_classes")]
    public async Task Planner_can_use_search_indexes(string query, string index)
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync(_cancellationToken);

        // An empty table is always cheapest to scan sequentially; this only proves the index is usable.
        await using (var disable = new NpgsqlCommand("SET LOCAL enable_seqscan = off", connection, transaction))
        {
            await disable.ExecuteNonQueryAsync(_cancellationToken);
        }

        await using var explain = new NpgsqlCommand("EXPLAIN " + query, connection, transaction);
        var plan = new List<string>();
        await using (var reader = await explain.ExecuteReaderAsync(_cancellationToken))
        {
            while (await reader.ReadAsync(_cancellationToken))
            {
                plan.Add(reader.GetString(0));
            }
        }

        string.Join('\n', plan).ShouldContain(index);
    }

    [Fact]
    public async Task Down_migration_removes_schema_but_keeps_extensions()
    {
        await using var db = CreateDbContext();
        var migrator = db.GetService<IMigrator>();
        await using var connection = await OpenAsync();

        try
        {
            await migrator.MigrateAsync("Initial", _cancellationToken);

            (await ScalarAsync<long>(connection,
                "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_name <> '__EFMigrationsHistory'")).ShouldBe(0);
            (await ScalarAsync<long>(connection, "SELECT count(*) FROM pg_proc WHERE proname = 'immutable_unaccent'")).ShouldBe(0);

            // Extensions may be shared with other objects or owned by another role, so Down leaves them installed.
            (await ScalarAsync<long>(connection, "SELECT count(*) FROM pg_extension WHERE extname IN ('unaccent', 'pg_trgm')")).ShouldBe(2);
        }
        finally
        {
            await migrator.MigrateAsync(cancellationToken: _cancellationToken);
        }

        (await ScalarAsync<string>(connection, "SELECT public.immutable_unaccent('Štít')")).ShouldBe("Stit");
    }

    private ApplicationDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>();
        options.UseCarotekaPostgres(Database.ConnectionString);
        return new ApplicationDbContext(options.Options, Options.Create(new CompendiumOptions { SrdOnly = false }));
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        return connection;
    }

    private async Task<T> ScalarAsync<T>(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(_cancellationToken))!;
    }

    private async Task<List<string>> NamesAsync(NpgsqlConnection connection, string sql, params NpgsqlParameter[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);

        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(_cancellationToken);
        while (await reader.ReadAsync(_cancellationToken))
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    // Raw SQL on purpose: these tests must reach the database constraints, which the domain would reject first.
    private async Task InsertSpellAsync(
        NpgsqlConnection connection,
        Guid id,
        string key,
        string language,
        string name,
        string? originalName = null,
        string origin = "Srd",
        bool isSrd = true,
        Guid? ownerUserId = null,
        string[]? classes = null,
        int? page = null,
        bool omitUpdatedAt = false)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO spells (
                id, key, language, name, original_name, source, page, is_srd, content_origin, owner_user_id, data_json,
                level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                classes, damage_types, saving_throws, updated_at)
            VALUES (
                @id, @key, @language, @name, @originalName, 'PHB', @page, @isSrd, @origin, @owner, '{}'::jsonb,
                3, 'Evocation', 'evocation', '1 action', '150 feet', 'V, S, M', 'Instantaneous', false, false,
                @classes, '{}', '{}', @updatedAt)
            """,
            connection);

        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("key", key);
        command.Parameters.AddWithValue("language", language);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("originalName", (object?)originalName ?? DBNull.Value);
        command.Parameters.AddWithValue("page", (object?)page ?? DBNull.Value);
        command.Parameters.AddWithValue("isSrd", isSrd);
        command.Parameters.AddWithValue("origin", origin);
        command.Parameters.AddWithValue("owner", (object?)ownerUserId ?? DBNull.Value);
        command.Parameters.AddWithValue("classes", classes ?? []);
        command.Parameters.AddWithValue(
            "updatedAt",
            ownerUserId is null || omitUpdatedAt ? DBNull.Value : DateTimeOffset.UtcNow);

        await command.ExecuteNonQueryAsync(_cancellationToken);
    }

    private async Task InsertUserAsync(NpgsqlConnection connection, Guid id)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO users (id, email, normalized_email, user_name, normalized_user_name, password_hash, security_stamp, created_at)
            VALUES (@id, @email, @normEmail, @name, @normName, 'hash', gen_random_uuid(), now())
            """,
            connection);

        var tag = id.ToString("N")[..12];
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("email", $"{tag}@caroteka.test");
        command.Parameters.AddWithValue("normEmail", $"{tag}@caroteka.test");
        command.Parameters.AddWithValue("name", $"u_{tag}");
        command.Parameters.AddWithValue("normName", $"u_{tag}");

        await command.ExecuteNonQueryAsync(_cancellationToken);
    }
}
