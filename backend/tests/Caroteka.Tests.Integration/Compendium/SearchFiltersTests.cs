using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Tests.Integration.Database;
using Npgsql;

namespace Caroteka.Tests.Integration.Compendium;

public class SearchFiltersTests(PostgresFixture database) : CompendiumApiTest(database)
{
    [Fact]
    public async Task Returns_tokens_with_localized_labels()
    {
        var filters = await GetJsonAsync("/api/v1/search/filters?language=cs");

        Strings(filters, "categories").ShouldBe(
            ["spells", "monsters", "items", "classes", "races", "backgrounds", "feats", "conditions", "books", "adventures"]);
        Strings(filters, "schoolsOfMagic").ShouldBe(["divination", "evocation"]);
        Strings(filters, "monsterTypes").ShouldBe(["beast", "dragon", "elemental", "fey", "humanoid"]);
        Strings(filters, "itemRarities").ShouldBe(["none", "common", "uncommon", "very rare"]);
        Strings(filters, "sources").ShouldBe(["DMG", "MM", "PHB", "TCV", "TST"]);
        Strings(filters, "hitDice").ShouldBe(["d6"]);
        Strings(filters, "challengeRatings").ShouldBe(["1/4", "1", "10", "17"]);

        var labels = filters.GetProperty("labels");
        labels.GetProperty("schoolsOfMagic").GetProperty("evocation").GetString().ShouldBe("Zaklínání");
        labels.GetProperty("schoolsOfMagic").GetProperty("divination").GetString().ShouldBe("Divination");
        labels.GetProperty("monsterTypes").GetProperty("humanoid").GetString().ShouldBe("humanoid");
        labels.GetProperty("itemRarities").GetProperty("very rare").GetString().ShouldBe("velmi vzácná");
    }

    [Fact]
    public async Task English_labels_drop_parenthesised_detail()
    {
        var filters = await GetJsonAsync("/api/v1/search/filters?language=en");

        var labels = filters.GetProperty("labels");
        labels.GetProperty("monsterTypes").GetProperty("humanoid").GetString().ShouldBe("Humanoid");
        labels.GetProperty("schoolsOfMagic").GetProperty("evocation").GetString().ShouldBe("Evocation");
    }

    [Fact]
    public async Task Anonymous_responses_are_cached_publicly_per_language()
    {
        using var first = await Client.GetAsync("/api/v1/search/filters?language=en", CancellationToken);
        first.Headers.CacheControl!.Public.ShouldBeTrue();
        first.Headers.CacheControl.MaxAge.ShouldBe(TimeSpan.FromMinutes(5));
        first.Headers.Vary.ShouldContain("Authorization");

        await AddSchoolAsync("necromancy");

        (await SchoolsAsync("language=en")).ShouldNotContain("necromancy");
        (await SchoolsAsync("language=cs")).ShouldContain("necromancy");
    }

    [Fact]
    public async Task Requests_with_credentials_bypass_the_cache_and_are_not_public()
    {
        (await SchoolsAsync("language=en")).ShouldNotContain("necromancy");
        await AddSchoolAsync("necromancy");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/search/filters?language=en");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "token");
        using var authorized = await Client.SendAsync(request, CancellationToken);

        Strings(await authorized.Content.ReadFromJsonAsync<JsonElement>(CancellationToken), "schoolsOfMagic").ShouldContain("necromancy");
        authorized.Headers.CacheControl.ShouldNotBeNull().Public.ShouldBeFalse();
        authorized.Headers.CacheControl!.NoStore.ShouldBeTrue();

        // The fresh authorized response must not have replaced the anonymous cache entry either.
        (await SchoolsAsync("language=en")).ShouldNotContain("necromancy");
    }

    [Fact]
    public async Task Invalid_language_is_rejected()
    {
        using var response = await Client.GetAsync("/api/v1/search/filters?language=de", CancellationToken);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.UnprocessableEntity);
        response.Headers.CacheControl!.Public.ShouldBeFalse();
    }

    private async Task<string[]> SchoolsAsync(string query) => Strings(await GetJsonAsync($"/api/v1/search/filters?{query}"), "schoolsOfMagic");

    private async Task AddSchoolAsync(string school)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(CancellationToken);
        await using var command = new NpgsqlCommand($"UPDATE spells SET school_token = '{school}' WHERE key = 'detect-testing|phb'", connection);
        await command.ExecuteNonQueryAsync(CancellationToken);
    }

    private static string[] Strings(JsonElement element, string property) =>
        [.. element.GetProperty(property).EnumerateArray().Select(item => item.GetString()!)];
}
