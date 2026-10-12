using System.Net;
using Caroteka.Domain.Compendium;
using Caroteka.Tests.Integration.Database;

namespace Caroteka.Tests.Integration.Compendium;

public class SpellEndpointTests(PostgresFixture database) : CompendiumApiTest(database)
{
    [Fact]
    public async Task Czech_listing_falls_back_to_english_for_untranslated_spells()
    {
        var page = await GetJsonAsync("/api/v1/spells?language=cs");

        var items = page.GetProperty("items").EnumerateArray().ToList();
        items.Select(item => (item.GetProperty("name").GetString(), item.GetProperty("language").GetString()))
            .ShouldBe([("Detect Testing", "en"), ("Kyselinová šipka", "cs"), ("Ohnivá koule", "cs")]);
        page.GetProperty("totalCount").GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task Default_language_comes_from_configuration()
    {
        (await GetNamesAsync("/api/v1/spells")).ShouldContain("Ohnivá koule");
        (await GetNamesAsync("/api/v1/spells?language=en")).ShouldBe(["Acid Arrow", "Detect Testing", "Fireball"]);
    }

    [Theory]
    [InlineData("school=evocation", "acid-arrow|phb,fireball|phb")]
    [InlineData("school=Evocation", "acid-arrow|phb,fireball|phb")]
    [InlineData("className=wizard", "acid-arrow|phb,fireball|phb")]
    [InlineData("className=ranger", "detect-testing|phb")]
    [InlineData("damageType=fire", "fireball|phb")]
    [InlineData("level=3", "fireball|phb")]
    [InlineData("isRitual=true", "detect-testing|phb")]
    [InlineData("requiresConcentration=true", "detect-testing|phb")]
    [InlineData("search=ACID", "acid-arrow|phb")]
    [InlineData("search=fireb", "fireball|phb")]
    [InlineData("search=%25", "")]
    [InlineData("source=phb&sortBy=level&sortDirection=desc", "fireball|phb,acid-arrow|phb,detect-testing|phb")]
    public async Task Filters_use_tokens_in_both_languages(string filter, string expected)
    {
        string[] keys = expected.Length == 0 ? [] : expected.Split(',');

        (await GetKeysAsync($"/api/v1/spells?language=cs&{filter}")).ShouldBe(keys);
        (await GetKeysAsync($"/api/v1/spells?language=en&{filter}")).ShouldBe(keys);
    }

    [Theory]
    [InlineData("OHNIVA")]
    [InlineData("ohnivá")]
    [InlineData("Fireball")]
    public async Task Search_ignores_case_and_diacritics_and_matches_the_english_name(string search)
    {
        (await GetNamesAsync($"/api/v1/spells?language=cs&search={Uri.EscapeDataString(search)}")).ShouldBe(["Ohnivá koule"]);
    }

    [Fact]
    public async Task Detail_returns_the_contract_shape()
    {
        var id = CompendiumId.Create(CompendiumCategory.Spell, "fireball|phb", CompendiumLanguage.Czech);

        var spell = await GetJsonAsync($"/api/v1/spells/{id}");

        spell.GetProperty("name").GetString().ShouldBe("Ohnivá koule");
        spell.GetProperty("originalName").GetString().ShouldBe("Fireball");
        spell.GetProperty("school").GetString().ShouldBe("Zaklínání");
        spell.GetProperty("classes").GetString().ShouldBe("Čaroděj, kouzelník");
        spell.GetProperty("level").GetInt32().ShouldBe(3);
        spell.GetProperty("dataJson").GetString()!.ShouldContain("Testovací text.");
    }

    [Fact]
    public async Task Unknown_id_is_not_found()
    {
        using var response = await Client.GetAsync($"/api/v1/spells/{Guid.NewGuid()}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("language=de")]
    [InlineData("sortBy=castingTime")]
    [InlineData("level=10")]
    [InlineData("pageSize=0")]
    public async Task Invalid_query_is_rejected(string query)
    {
        using var response = await Client.GetAsync($"/api/v1/spells?{query}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }
}
