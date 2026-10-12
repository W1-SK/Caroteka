using System.Net;
using Caroteka.Domain.Compendium;
using Caroteka.Tests.Integration.Database;

namespace Caroteka.Tests.Integration.Compendium;

public class CompendiumCollectionTests(PostgresFixture database) : CompendiumApiTest(database)
{
    [Theory]
    [InlineData("items?type=potion", "potion-of-testing|dmg,shiny-potion|tst")]
    [InlineData("items?rarity=very%20rare&requiresAttunement=true", "staff-of-testing|dmg")]
    [InlineData("items?type=melee%20weapon&sortBy=rarity", "longsword|phb")]
    [InlineData("races?size=medium", "dwarf|phb")]
    [InlineData("races?size=small", "")]
    [InlineData("classes?hitDie=d6&primaryAbility=intel", "wizard|phb")]
    [InlineData("classes?hitDie=8", "")]
    [InlineData("backgrounds?search=acol", "acolyte|phb")]
    [InlineData("feats?search=grap", "grappler|phb")]
    [InlineData("conditions?type=disease", "sight-rot|dmg")]
    [InlineData("conditions?type=condition", "blinded|phb")]
    [InlineData("books?group=supplement", "test-supplement|tst")]
    [InlineData("books?sortBy=published&sortDirection=desc&pageSize=1", "test-supplement|tst")]
    [InlineData("adventures?minLevel=5&maxLevel=10", "test-caverns|tcv")]
    [InlineData("adventures?minLevel=6", "")]
    public async Task Collection_filters(string url, string expected)
    {
        string[] keys = expected.Length == 0 ? [] : expected.Split(',');

        (await GetKeysAsync($"/api/v1/{url}&language=cs")).ShouldBe(keys);
    }

    [Theory]
    [InlineData("spells", CompendiumCategory.Spell, "fireball|phb")]
    [InlineData("monsters", CompendiumCategory.Monster, "goblin|mm")]
    [InlineData("items", CompendiumCategory.Item, "longsword|phb")]
    [InlineData("classes", CompendiumCategory.Class, "wizard|phb")]
    [InlineData("races", CompendiumCategory.Race, "dwarf|phb")]
    [InlineData("backgrounds", CompendiumCategory.Background, "acolyte|phb")]
    [InlineData("feats", CompendiumCategory.Feat, "grappler|phb")]
    [InlineData("conditions", CompendiumCategory.Condition, "blinded|phb")]
    [InlineData("books", CompendiumCategory.Book, "test-player-book|phb")]
    [InlineData("adventures", CompendiumCategory.Adventure, "test-caverns|tcv")]
    public async Task Detail_is_found_by_deterministic_id_and_unknown_id_is_404(string collection, CompendiumCategory category, string key)
    {
        var id = CompendiumId.Create(category, key, CompendiumLanguage.English);

        var entry = await GetJsonAsync($"/api/v1/{collection}/{id}");
        entry.GetProperty("id").GetGuid().ShouldBe(id);
        entry.GetProperty("key").GetString().ShouldBe(key);
        entry.GetProperty("dataJson").GetString().ShouldNotBeNullOrEmpty();

        using var missing = await Client.GetAsync($"/api/v1/{collection}/{Guid.NewGuid()}", CancellationToken);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        missing.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Theory]
    [InlineData("classes?hitDie=x8")]
    [InlineData("adventures?minLevel=10&maxLevel=5")]
    [InlineData("books?sortBy=author")]
    [InlineData("conditions?search=" + "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("feats?page=0")]
    public async Task Invalid_query_is_rejected(string url)
    {
        using var response = await Client.GetAsync($"/api/v1/{url}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }
}
