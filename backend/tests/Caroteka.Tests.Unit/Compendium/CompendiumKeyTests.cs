using Caroteka.Domain;
using Caroteka.Domain.Compendium;

namespace Caroteka.Tests.Unit.Compendium;

public class CompendiumKeyTests
{
    [Theory]
    [InlineData("Fireball", "fireball")]
    [InlineData("+1 Longsword", "+1-longsword")]
    [InlineData("Tasha's Hideous Laughter", "tasha's-hideous-laughter")]
    [InlineData("Tasha’s Hideous Laughter", "tasha's-hideous-laughter")]
    [InlineData("Bag of Tricks, Gray", "bag-of-tricks-gray")]
    [InlineData("Potion of Giant Strength (Hill)", "potion-of-giant-strength-hill")]
    [InlineData("  Ohnivá   koule ", "ohniva-koule")]
    [InlineData("Mordenkainen's Sword_v2%", "mordenkainen's-sword-v2")]
    public void Slugify_produces_valid_slugs(string name, string expected)
    {
        var slug = CompendiumKey.Slugify(name);

        slug.ShouldBe(expected);
        Should.NotThrow(() => CreateOfficial($"{slug}|phb"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("---")]
    public void Slugify_rejects_names_without_usable_characters(string name)
    {
        Should.Throw<DomainException>(() => CompendiumKey.Slugify(name));
    }

    [Theory]
    [InlineData("fire ball|phb")]
    [InlineData("fire%ball|phb")]
    [InlineData("fire_ball|phb")]
    [InlineData("fire\tball|phb")]
    [InlineData("fire\u0000ball|phb")]
    [InlineData("-fireball|phb")]
    [InlineData("fireball|p:hb")]
    [InlineData("fireball|phb+")]
    [InlineData("fireball|-phb")]
    [InlineData("fireball|hb:not-a-guid")]
    [InlineData("fireball|hb:0B9F3C62-5D0E-4A51-9A39-0C3F8F0F6D11")]
    [InlineData("fireball|hb:{0b9f3c62-5d0e-4a51-9a39-0c3f8f0f6d11}")]
    public void Rejects_unsafe_characters(string key)
    {
        Should.Throw<DomainException>(() => CreateOfficial(key));
    }

    [Theory]
    [InlineData("fireball|phb")]
    [InlineData("+2-shield|dmg")]
    [InlineData("tasha's-hideous-laughter|xge")]
    [InlineData("artificer|ua2020subclassesrevisited")]
    [InlineData("hammer|aitfr-avt")]
    [InlineData("v.1|ps-x")]
    public void Accepts_official_keys(string key)
    {
        Should.NotThrow(() => CreateOfficial(key));
    }

    [Fact]
    public void Homebrew_key_round_trips_owner()
    {
        var owner = Guid.NewGuid();

        var key = CompendiumKey.ForHomebrew("my-spell", owner);

        key.ShouldBe($"my-spell|hb:{owner:D}");
        CompendiumKey.IsHomebrew(key).ShouldBeTrue();
        CompendiumKey.IsHomebrew("my-spell|phb").ShouldBeFalse();
    }

    [Fact]
    public void Homebrew_slug_is_validated()
    {
        Should.Throw<DomainException>(() => CompendiumKey.ForHomebrew("My Spell", Guid.NewGuid()));
    }

    private static Condition CreateOfficial(string key) => new(
        new CompendiumEntryHeader(key, "en", "Entry", null, "PHB", null, ContentOrigin.Full, false, null, "{}"),
        "Condition", "condition");
}
