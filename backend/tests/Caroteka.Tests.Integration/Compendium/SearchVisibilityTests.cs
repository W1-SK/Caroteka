using System.Text.Json;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Npgsql;

namespace Caroteka.Tests.Integration.Compendium;

public class SrdLockedSearchFiltersTests(PostgresFixture database) : CompendiumApiTest(database)
{
    protected override CarotekaApiFactory Configure(CarotekaApiFactory factory) => factory.WithSetting("Compendium:SrdOnly", "true");

    [Fact]
    public async Task Filter_metadata_lists_only_srd_values()
    {
        var filters = await GetJsonAsync("/api/v1/search/filters?language=cs");

        Strings(filters, "schoolsOfMagic").ShouldBe(["evocation"]);
        Strings(filters, "monsterTypes").ShouldBe(["beast", "humanoid"]);
        Strings(filters, "itemRarities").ShouldBe(["none", "common"]);
        Strings(filters, "sources").ShouldBe(["DMG", "MM", "PHB"]);
        Strings(filters, "challengeRatings").ShouldBe(["1/4", "1"]);
        Strings(filters, "hitDice").ShouldBe(["d6"]);

        // Labels come from SRD rows only: the commercial Czech translation is hidden, so English labels remain.
        var labels = filters.GetProperty("labels");
        labels.GetProperty("schoolsOfMagic").EnumerateObject().Select(p => $"{p.Name}={p.Value.GetString()}").ShouldBe(["evocation=Evocation"]);
        labels.GetProperty("monsterTypes").TryGetProperty("dragon", out _).ShouldBeFalse();
        labels.GetProperty("itemRarities").TryGetProperty("very rare", out _).ShouldBeFalse();
    }

    private static string[] Strings(JsonElement element, string property) =>
        [.. element.GetProperty(property).EnumerateArray().Select(item => item.GetString()!)];
}

public class HomebrewSearchVisibilityTests(PostgresFixture database) : CompendiumApiTest(database)
{
    [Fact]
    public async Task Homebrew_is_absent_from_quick_search_and_filter_metadata()
    {
        var owner = Guid.NewGuid();
        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(CancellationToken);
            await using var command = new NpgsqlCommand($"""
                INSERT INTO users (id, email, normalized_email, user_name, normalized_user_name, password_hash, created_at)
                VALUES ('{owner}', 'hb-{owner:N}@caroteka.test', 'hb-{owner:N}@caroteka.test', 'hb_{owner.ToString("N")[..12]}', 'hb_{owner.ToString("N")[..12]}', 'hash', now());
                INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json,
                    level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                    classes, damage_types, saving_throws)
                VALUES (gen_random_uuid(), 'homebrew-blast|hb:{owner}', 'en', 'Homebrew Blast', 'HB', false, 'Homebrew', '{owner}', '{"{}"}',
                    3, 'Necromancy', 'necromancy', '1 action', 'Self', 'V', 'Instantaneous', false, false, '{"{}"}', '{"{}"}', '{"{}"}');
                """, connection);
            await command.ExecuteNonQueryAsync(CancellationToken);
        }

        (await GetJsonAsync("/api/v1/search?q=homebrew&language=en")).EnumerateArray().ShouldBeEmpty();

        var filters = await GetJsonAsync("/api/v1/search/filters?language=en");
        filters.GetProperty("sources").EnumerateArray().Select(source => source.GetString()).ShouldNotContain("HB");
        filters.GetProperty("schoolsOfMagic").EnumerateArray().Select(school => school.GetString()).ShouldNotContain("necromancy");
    }
}
