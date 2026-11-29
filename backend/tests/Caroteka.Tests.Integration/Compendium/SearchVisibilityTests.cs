using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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
                INSERT INTO users (id, email, normalized_email, user_name, normalized_user_name, password_hash, security_stamp, created_at)
                VALUES ('{owner}', 'hb-{owner:N}@caroteka.test', 'hb-{owner:N}@caroteka.test', 'hb_{owner.ToString("N")[..12]}', 'hb_{owner.ToString("N")[..12]}', 'hash', gen_random_uuid(), now());
                INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json,
                    level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                    classes, damage_types, saving_throws, updated_at)
                VALUES (gen_random_uuid(), 'homebrew-blast|hb:{owner}', 'en', 'Homebrew Blast', 'HB', false, 'Homebrew', '{owner}', '{"{}"}',
                    3, 'Necromancy', 'necromancy', '1 action', 'Self', 'V', 'Instantaneous', false, false, '{"{}"}', '{"{}"}', '{"{}"}', now());
                """, connection);
            await command.ExecuteNonQueryAsync(CancellationToken);
        }

        (await GetJsonAsync("/api/v1/search?q=homebrew&language=en")).EnumerateArray().ShouldBeEmpty();

        var filters = await GetJsonAsync("/api/v1/search/filters?language=en");
        filters.GetProperty("sources").EnumerateArray().Select(source => source.GetString()).ShouldNotContain("HB");
        filters.GetProperty("schoolsOfMagic").EnumerateArray().Select(school => school.GetString()).ShouldNotContain("necromancy");
    }

    [Fact]
    public async Task Owner_does_not_see_own_homebrew_in_search_or_filters()
    {
        using var registerOwner = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "searchowner@caroteka.test",
            userName = "SearchOwner",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, CancellationToken);
        registerOwner.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var ownerDoc = JsonDocument.Parse(await registerOwner.Content.ReadAsStreamAsync(CancellationToken));
        var owner = ownerDoc.RootElement.GetProperty("userId").GetGuid();
        var ownerJwt = ownerDoc.RootElement.GetProperty("accessToken").GetString()!;

        using var registerOther = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "searchother@caroteka.test",
            userName = "SearchOther",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, CancellationToken);
        registerOther.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var otherDoc = JsonDocument.Parse(await registerOther.Content.ReadAsStreamAsync(CancellationToken));
        var otherJwt = otherDoc.RootElement.GetProperty("accessToken").GetString()!;

        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(CancellationToken);
            await using var command = new NpgsqlCommand($"""
                INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json,
                    level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                    classes, damage_types, saving_throws, updated_at)
                VALUES (gen_random_uuid(), 'homebrew-blast|hb:{owner:D}', 'en', 'Homebrew Blast', 'HB', false, 'Homebrew', '{owner:D}', '{"{}"}',
                    3, 'Necromancy', 'necromancy', '1 action', 'Self', 'V', 'Instantaneous', false, false, '{"{}"}', '{"{}"}', '{"{}"}', now());
                """, connection);
            await command.ExecuteNonQueryAsync(CancellationToken);
        }

        // Warm anonymous cache first.
        var anonFilters = await GetJsonAsync("/api/v1/search/filters?language=en");
        anonFilters.GetProperty("sources").EnumerateArray().Select(source => source.GetString()).ShouldNotContain("HB");

        // The owner bypasses the cache but still gets official content only.
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerJwt);
        (await GetJsonAsync("/api/v1/search?q=homebrew&language=en")).EnumerateArray().ShouldBeEmpty();
        var ownerFilters = await GetJsonAsync("/api/v1/search/filters?language=en");
        ownerFilters.GetProperty("sources").EnumerateArray().Select(source => source.GetString()).ShouldNotContain("HB");
        ownerFilters.GetProperty("schoolsOfMagic").EnumerateArray().Select(school => school.GetString()).ShouldNotContain("necromancy");

        // Another authenticated user still sees neither.
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherJwt);
        (await GetJsonAsync("/api/v1/search?q=homebrew&language=en")).EnumerateArray().ShouldBeEmpty();
        var otherFilters = await GetJsonAsync("/api/v1/search/filters?language=en");
        otherFilters.GetProperty("sources").EnumerateArray().Select(source => source.GetString()).ShouldNotContain("HB");

        // Anonymous cache remains clean.
        Client.DefaultRequestHeaders.Authorization = null;
        var anonAfter = await GetJsonAsync("/api/v1/search/filters?language=en");
        anonAfter.GetProperty("sources").EnumerateArray().Select(source => source.GetString()).ShouldNotContain("HB");
    }
}
