using Caroteka.Tests.Integration.Database;

namespace Caroteka.Tests.Integration.Compendium;

public class MonsterEndpointTests(PostgresFixture database) : CompendiumApiTest(database)
{
    private static readonly string[] Unrated = ["elemental-spirit|mm", "elemental-spirit-cold|mm", "elemental-spirit-fire|mm", "mystery-beast|mm"];

    [Theory]
    [InlineData("asc")]
    [InlineData("desc")]
    public async Task Creatures_without_challenge_rating_sort_last_in_both_directions(string direction)
    {
        var keys = await GetKeysAsync($"/api/v1/monsters?language=en&sortBy=cr&sortDirection={direction}&pageSize=100");

        keys.Length.ShouldBe(13);
        keys[^Unrated.Length..].ShouldBe(Unrated, ignoreOrder: true);
        keys[0].ShouldBe(direction == "asc" ? "dire-wolf-variant|mm" : "test-dragon-ancient|mm");
    }

    [Theory]
    [InlineData("minCr=0")]
    [InlineData("maxCr=30")]
    public async Task Challenge_rating_range_excludes_unrated_creatures(string filter)
    {
        var keys = await GetKeysAsync($"/api/v1/monsters?language=en&{filter}&pageSize=100");

        keys.Length.ShouldBe(9);
        keys.ShouldNotContain(key => Unrated.Contains(key));
    }

    [Fact]
    public async Task Challenge_rating_range_is_inclusive()
    {
        (await GetKeysAsync("/api/v1/monsters?language=en&minCr=1&maxCr=10&sortBy=cr"))
            .ShouldBe(["dire-wolf|mm", "goblin-chief|tst", "goblin-warlord|tst", "test-dragon|mm"]);
    }

    [Fact]
    public async Task Unrated_creature_returns_null_challenge_rating_and_placeholder()
    {
        var page = await GetJsonAsync("/api/v1/monsters?language=en&search=mystery");
        var monster = page.GetProperty("items")[0];

        monster.GetProperty("challengeRating").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        monster.GetProperty("challengeRatingString").GetString().ShouldBe("—");
    }

    [Theory]
    [InlineData("type=humanoid", "goblin|mm,goblin-chief|tst,goblin-warlord|tst")]
    [InlineData("size=small&type=fey", "fey-goblin|tst")]
    [InlineData("alignment=chaotic%20evil", "test-dragon|mm,test-dragon-ancient|mm")]
    [InlineData("alignment=Chaotic%20Evil", "test-dragon|mm,test-dragon-ancient|mm")]
    public async Task Token_filters_match_translated_records(string filter, string expected)
    {
        var expectedKeys = expected.Split(',');

        (await GetKeysAsync($"/api/v1/monsters?language=en&{filter}")).ShouldBe(expectedKeys);
        (await GetKeysAsync($"/api/v1/monsters?language=cs&{filter}")).ShouldBe(expectedKeys);
    }

    [Theory]
    [InlineData("minCr=-1")]
    [InlineData("maxCr=31")]
    [InlineData("minCr=5&maxCr=1")]
    [InlineData("sortBy=strength")]
    public async Task Invalid_query_is_rejected(string query)
    {
        using var response = await Client.GetAsync($"/api/v1/monsters?{query}", CancellationToken);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.UnprocessableEntity);
    }
}
