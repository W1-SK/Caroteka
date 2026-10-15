using System.Net;
using System.Text.Json;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Compendium;

public class QuickSearchTests(PostgresFixture database) : CompendiumApiTest(database)
{
    [Fact]
    public async Task Returns_a_plain_array_across_collections_with_prefix_matches_first()
    {
        var results = await SearchAsync("q=goblin&language=en&limit=50");

        results.Select(Describe).ShouldBe(
        [
            "monsters:Fey Goblin",
            "monsters:Goblin",
            "monsters:Goblin Chief",
            "monsters:Goblin Warlord",
        ], ignoreOrder: true);
        results.Take(3).Select(Describe).ShouldNotContain("monsters:Fey Goblin");
        results.First().GetProperty("name").GetString().ShouldBe("Goblin");
        results.First().GetProperty("badge").GetString().ShouldBe("CR 1/4");
    }

    [Fact]
    public async Task Czech_search_prefers_translations_and_matches_english_names()
    {
        var results = await SearchAsync("q=fireball&language=cs");

        var hit = results.ShouldHaveSingleItem();
        hit.GetProperty("name").GetString().ShouldBe("Ohnivá koule");
        hit.GetProperty("category").GetString().ShouldBe("spells");
        hit.GetProperty("snippet").GetString().ShouldBe("Fireball");
        hit.GetProperty("badge").GetString().ShouldBe("Zaklínání");
        hit.GetProperty("language").GetString().ShouldBe("cs");
    }

    [Theory]
    [InlineData("cs")]
    [InlineData("en")]
    public async Task Product_names_of_renamed_srd_content_are_not_searchable(string language)
    {
        (await SearchAsync($"q=melf&language={language}")).ShouldBeEmpty();
        (await SearchAsync($"q=acid&language={language}")).ShouldHaveSingleItem().GetProperty("snippet").ValueKind
            .ShouldBe(language == "cs" ? JsonValueKind.String : JsonValueKind.Null);
    }

    [Fact]
    public async Task Search_ignores_diacritics_and_case()
    {
        (await SearchAsync("q=OSLEPENY&language=cs")).Select(Describe).ShouldBe(["conditions:Oslepený"]);
    }

    [Fact]
    public async Task Limit_caps_the_result_count()
    {
        (await SearchAsync("q=e&language=en&limit=3")).Count.ShouldBe(3);
        (await SearchAsync("q=e&language=en")).Count.ShouldBe(10);
    }

    [Theory]
    [InlineData("")]
    [InlineData("q=")]
    [InlineData("q=goblin&limit=0")]
    [InlineData("q=goblin&limit=51")]
    [InlineData("q=goblin&language=xx")]
    public async Task Invalid_query_is_rejected(string query)
    {
        using var response = await Client.GetAsync($"/api/v1/search?{query}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    private async Task<List<JsonElement>> SearchAsync(string query)
    {
        var results = await GetJsonAsync($"/api/v1/search?{query}");
        results.ValueKind.ShouldBe(JsonValueKind.Array);
        return [.. results.EnumerateArray()];
    }

    private static string Describe(JsonElement item) => $"{item.GetProperty("category").GetString()}:{item.GetProperty("name").GetString()}";
}

public class SrdLockedQuickSearchTests(PostgresFixture database) : CompendiumApiTest(database)
{
    protected override CarotekaApiFactory Configure(CarotekaApiFactory factory) => factory.WithSetting("Compendium:SrdOnly", "true");

    [Fact]
    public async Task Locked_search_returns_only_srd_records()
    {
        var results = await GetJsonAsync("/api/v1/search?q=e&language=cs&limit=50");

        results.EnumerateArray().ShouldNotBeEmpty();
        results.EnumerateArray().ShouldAllBe(item => item.GetProperty("language").GetString() == "en");
        results.EnumerateArray().Select(item => item.GetProperty("name").GetString()).ShouldNotContain("Detect Testing");
    }
}
