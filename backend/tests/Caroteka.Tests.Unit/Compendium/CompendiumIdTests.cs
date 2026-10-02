using Caroteka.Domain.Compendium;

namespace Caroteka.Tests.Unit.Compendium;

public class CompendiumIdTests
{
    private static readonly Guid DnsNamespace = new("6ba7b810-9dad-11d1-80b4-00c04fd430c8");

    [Fact]
    public void Matches_rfc_9562_test_vector()
    {
        CompendiumId.CreateV5(DnsNamespace, "www.example.com")
            .ShouldBe(new Guid("2ed6657d-e927-568b-95e1-2665a8aea6a2"));
    }

    [Fact]
    public void Sets_version_5_and_rfc_variant()
    {
        var id = CompendiumId.Create(CompendiumCategory.Spell, "fireball|phb", "en").ToString();

        id[14].ShouldBe('5');
        "89ab".ShouldContain(id[19]);
    }

    // Pinned value: changing the namespace or the name format would silently re-key every record.
    [Fact]
    public void Is_stable_across_releases()
    {
        CompendiumId.Create(CompendiumCategory.Spell, "fireball|phb", "en")
            .ShouldBe(new Guid("08d816d2-d2be-59af-9dcc-deadfb19c0a2"));
    }

    [Fact]
    public void Is_deterministic()
    {
        CompendiumId.Create(CompendiumCategory.Monster, "goblin|mm", "cs")
            .ShouldBe(CompendiumId.Create(CompendiumCategory.Monster, "goblin|mm", "cs"));
    }

    [Fact]
    public void Differs_by_category()
    {
        CompendiumId.Create(CompendiumCategory.Spell, "shield|phb", "en")
            .ShouldNotBe(CompendiumId.Create(CompendiumCategory.Item, "shield|phb", "en"));
    }

    [Fact]
    public void Differs_by_language()
    {
        CompendiumId.Create(CompendiumCategory.Spell, "fireball|phb", "en")
            .ShouldNotBe(CompendiumId.Create(CompendiumCategory.Spell, "fireball|phb", "cs"));
    }

    [Fact]
    public void Every_category_has_a_distinct_keyword()
    {
        var keywords = Enum.GetValues<CompendiumCategory>().Select(c => c.ToKeyword()).ToList();

        keywords.Count.ShouldBe(10);
        keywords.Distinct(StringComparer.Ordinal).Count().ShouldBe(keywords.Count);
    }
}
