using Caroteka.Domain;
using Caroteka.Domain.Compendium;

namespace Caroteka.Tests.Unit.Compendium;

public class CompendiumEntryTests
{
    private static readonly Guid Owner = new("0b9f3c62-5d0e-4a51-9a39-0c3f8f0f6d11");

    [Fact]
    public void Official_srd_entry_gets_deterministic_id()
    {
        var condition = new Condition(Header("blinded|phb", ContentOrigin.Srd, isSrd: true), "Condition", "condition");

        condition.Id.ShouldBe(CompendiumId.Create(CompendiumCategory.Condition, "blinded|phb", "en"));
        condition.IsSrd.ShouldBeTrue();
        condition.OwnerUserId.ShouldBeNull();
    }

    [Theory]
    [InlineData(ContentOrigin.Full)]
    [InlineData(ContentOrigin.Homebrew)]
    public void Non_srd_origin_cannot_be_marked_as_srd(ContentOrigin origin)
    {
        var owner = origin == ContentOrigin.Homebrew ? Owner : (Guid?)null;
        var key = owner is null ? "blinded|phb" : CompendiumKey.ForHomebrew("blinded", Owner);

        Should.Throw<DomainException>(() => new Condition(Header(key, origin, isSrd: true, owner), "Condition", "condition"));
    }

    [Fact]
    public void Srd_origin_must_be_marked_as_srd()
    {
        Should.Throw<DomainException>(() => new Condition(Header("blinded|phb", ContentOrigin.Srd, isSrd: false), "Condition", "condition"));
    }

    [Fact]
    public void Homebrew_requires_owner()
    {
        Should.Throw<DomainException>(() =>
            new Condition(Header(CompendiumKey.ForHomebrew("dazed", Owner), ContentOrigin.Homebrew, isSrd: false), "Condition", "condition"));
    }

    [Theory]
    [InlineData(ContentOrigin.Srd, true)]
    [InlineData(ContentOrigin.Full, false)]
    public void Official_content_cannot_have_owner(ContentOrigin origin, bool isSrd)
    {
        Should.Throw<DomainException>(() => new Condition(Header("blinded|phb", origin, isSrd, Owner), "Condition", "condition"));
    }

    [Fact]
    public void Homebrew_with_owner_and_owner_key_is_valid()
    {
        var key = CompendiumKey.ForHomebrew("dazed", Owner);

        var condition = new Condition(Header(key, ContentOrigin.Homebrew, isSrd: false, Owner), "Condition", "condition");

        condition.Key.ShouldBe($"dazed|hb:{Owner:D}");
        condition.OwnerUserId.ShouldBe(Owner);
    }

    [Fact]
    public void Homebrew_key_must_belong_to_owner()
    {
        var key = CompendiumKey.ForHomebrew("dazed", Guid.NewGuid());

        Should.Throw<DomainException>(() => new Condition(Header(key, ContentOrigin.Homebrew, isSrd: false, Owner), "Condition", "condition"));
    }

    [Fact]
    public void Homebrew_must_use_homebrew_key()
    {
        Should.Throw<DomainException>(() => new Condition(Header("dazed|phb", ContentOrigin.Homebrew, isSrd: false, Owner), "Condition", "condition"));
    }

    [Fact]
    public void Official_content_cannot_use_homebrew_key()
    {
        var key = CompendiumKey.ForHomebrew("dazed", Owner);

        Should.Throw<DomainException>(() => new Condition(Header(key, ContentOrigin.Full, isSrd: false), "Condition", "condition"));
    }

    [Fact]
    public void Homebrew_owner_cannot_be_empty_guid()
    {
        Should.Throw<DomainException>(() => CompendiumKey.ForHomebrew("dazed", Guid.Empty));
    }

    [Theory]
    [InlineData("de")]
    [InlineData("EN")]
    [InlineData("")]
    public void Rejects_unsupported_language(string language)
    {
        Should.Throw<DomainException>(() =>
            new Condition(Header("blinded|phb", ContentOrigin.Srd, isSrd: true) with { Language = language }, "Condition", "condition"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("blinded")]
    [InlineData("Blinded|phb")]
    [InlineData("blinded|")]
    [InlineData("|phb")]
    [InlineData("a|b|c")]
    [InlineData("blinded |phb")]
    public void Rejects_malformed_key(string key)
    {
        Should.Throw<DomainException>(() => new Condition(Header(key, ContentOrigin.Full, isSrd: false), "Condition", "condition"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Rejects_empty_name(string name)
    {
        Should.Throw<DomainException>(() =>
            new Condition(Header("blinded|phb", ContentOrigin.Srd, isSrd: true) with { Name = name }, "Condition", "condition"));
    }

    [Fact]
    public void Rejects_empty_data_json()
    {
        Should.Throw<DomainException>(() =>
            new Condition(Header("blinded|phb", ContentOrigin.Srd, isSrd: true) with { DataJson = " " }, "Condition", "condition"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10)]
    public void Spell_level_must_be_between_0_and_9(int level)
    {
        Should.Throw<DomainException>(() => CreateSpell(level, classes: ["wizard"]));
    }

    [Fact]
    public void Spell_tokens_are_normalized()
    {
        var spell = CreateSpell(3, classes: [" Wizard", "sorcerer", "wizard"]);

        spell.Classes.ShouldBe(["sorcerer", "wizard"]);
    }

    [Theory]
    [InlineData("kouzelník")]
    [InlineData("")]
    [InlineData("wizard,cleric")]
    public void Spell_tokens_must_be_canonical(string token)
    {
        Should.Throw<DomainException>(() => CreateSpell(3, classes: [token]));
    }

    [Fact]
    public void Monster_challenge_rating_cannot_exceed_30()
    {
        Should.Throw<DomainException>(() => new Monster(
            Header("tarrasque|mm", ContentOrigin.Full, isSrd: false),
            "Gargantuan", "gargantuan", "Monstrosity", "monstrosity", "Unaligned", "unaligned", 25, 676, "33d20 + 330", "40 ft.", 31m, "31",
            new AbilityScores(30, 11, 30, 3, 11, 11)));
    }

    [Fact]
    public void Ability_scores_must_be_between_1_and_30()
    {
        Should.Throw<DomainException>(() => new AbilityScores(0, 10, 10, 10, 10, 10));
    }

    [Fact]
    public void Adventure_min_level_cannot_exceed_max_level()
    {
        Should.Throw<DomainException>(() =>
            new Adventure(Header("lmop|lmop", ContentOrigin.Full, isSrd: false), "LMoP", minLevel: 5, maxLevel: 1));
    }

    [Fact]
    public void Item_rejects_attunement_requirement_without_attunement()
    {
        Should.Throw<DomainException>(() => new Item(
            Header("ring-of-protection|dmg", ContentOrigin.Full, isSrd: false),
            "Ring", "ring", "Rare", "rare", requiresAttunement: false, attunementRequirement: "by a wizard"));
    }

    [Fact]
    public void Item_keeps_attunement_requirement_when_attuned()
    {
        var item = new Item(
            Header("staff-of-power|dmg", ContentOrigin.Full, isSrd: false),
            "Staff", "staff", "Very Rare", "very rare", requiresAttunement: true, attunementRequirement: "by a sorcerer, warlock, or wizard");

        item.AttunementRequirement.ShouldBe("by a sorcerer, warlock, or wizard");
    }

    [Fact]
    public void Single_value_tokens_are_normalized()
    {
        var spell = CreateSpell(3, classes: ["wizard"]);

        spell.School.ShouldBe("Evocation");
        spell.SchoolToken.ShouldBe("evocation");
    }

    [Theory]
    [InlineData("evocation, abjuration")]
    [InlineData("vymítání")]
    [InlineData("")]
    public void Single_value_tokens_must_be_canonical(string token)
    {
        Should.Throw<DomainException>(() => new Condition(Header("blinded|phb", ContentOrigin.Srd, isSrd: true), "Oslepený", token));
    }

    [Theory]
    [InlineData("[1, 2]")]
    [InlineData("\"text\"")]
    [InlineData("{ not json")]
    public void Data_json_must_be_a_json_object(string json)
    {
        Should.Throw<DomainException>(() =>
            new Condition(Header("blinded|phb", ContentOrigin.Srd, isSrd: true) with { DataJson = json }, "Condition", "condition"));
    }

    [Fact]
    public void Monster_without_challenge_rating_gets_placeholder_display()
    {
        var monster = CreateMonster(challengeRating: null, display: null);

        monster.ChallengeRating.ShouldBeNull();
        monster.ChallengeRatingDisplay.ShouldBe(Monster.UnratedDisplay);
    }

    [Fact]
    public void Rated_monster_requires_display()
    {
        Should.Throw<DomainException>(() => CreateMonster(challengeRating: 0.125m, display: null));
    }

    [Fact]
    public void Monster_challenge_rating_cannot_be_negative()
    {
        Should.Throw<DomainException>(() => CreateMonster(challengeRating: -1m, display: "-1"));
    }

    [Fact]
    public void Update_replaces_values_and_keeps_identity()
    {
        var spell = CreateSpell(3, classes: ["wizard"]);
        var id = spell.Id;

        spell.Update(
            Header("fireball|phb", ContentOrigin.Full, isSrd: false) with { Name = "Fireball", Page = 241 },
            4, "Evocation", "evocation", "1 action", "150 feet", "V, S, M", "Instantaneous",
            isRitual: false, requiresConcentration: false, classes: ["sorcerer", "wizard"]);

        spell.Id.ShouldBe(id);
        spell.Level.ShouldBe(4);
        spell.Name.ShouldBe("Fireball");
        spell.Page.ShouldBe(241);
        spell.ContentOrigin.ShouldBe(ContentOrigin.Full);
        spell.IsSrd.ShouldBeFalse();
        spell.Classes.ShouldBe(["sorcerer", "wizard"]);
    }

    [Theory]
    [InlineData("magic-missile|phb", "en")]
    [InlineData("fireball|phb", "cs")]
    public void Update_cannot_change_key_or_language(string key, string language)
    {
        var condition = new Condition(Header("fireball|phb", ContentOrigin.Srd, isSrd: true), "Condition", "condition");

        Should.Throw<DomainException>(() => condition.Update(
            Header(key, ContentOrigin.Srd, isSrd: true) with { Language = language }, "Condition", "condition"));
    }

    [Fact]
    public void Update_cannot_change_owner()
    {
        var key = CompendiumKey.ForHomebrew("dazed", Owner);
        var condition = new Condition(Header(key, ContentOrigin.Homebrew, isSrd: false, Owner), "Condition", "condition");

        Should.Throw<DomainException>(() => condition.Update(
            Header(key, ContentOrigin.Full, isSrd: false), "Condition", "condition"));
    }

    [Fact]
    public void Update_enforces_entity_invariants()
    {
        var monster = CreateMonster(challengeRating: 1m, display: "1");

        Should.Throw<DomainException>(() => monster.Update(
            Header("goblin|mm", ContentOrigin.Full, isSrd: false),
            "Small", "small", "Humanoid", "humanoid", "Neutral Evil", "neutral evil", 15, 7, "2d6", "30 ft.", 31m, "31",
            new AbilityScores(8, 14, 10, 10, 8, 8)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n ")]
    public void Blank_description_is_stored_as_null(string? markdown)
    {
        var condition = new Condition(Header("blinded|phb", ContentOrigin.Srd, isSrd: true), "Condition", "condition");
        condition.SetDescription("Old text.");

        condition.SetDescription(markdown);

        condition.DescriptionMd.ShouldBeNull();
    }

    [Fact]
    public void Description_is_stored_verbatim()
    {
        var condition = new Condition(Header("blinded|phb", ContentOrigin.Srd, isSrd: true), "Condition", "condition");

        condition.SetDescription("- **Blinded.** Cannot see.\n");

        condition.DescriptionMd.ShouldBe("- **Blinded.** Cannot see.\n");
    }

    private static Monster CreateMonster(decimal? challengeRating, string? display) => new(
        Header("goblin|mm", ContentOrigin.Full, isSrd: false),
        "Small", "small", "Humanoid", "humanoid", "Neutral Evil", "neutral evil", 15, 7, "2d6", "30 ft.",
        challengeRating, display, new AbilityScores(8, 14, 10, 10, 8, 8));

    private static Spell CreateSpell(int level, IEnumerable<string> classes) => new(
        Header("fireball|phb", ContentOrigin.Srd, isSrd: true),
        level,
        "Evocation",
        "evocation",
        "1 action",
        "150 feet",
        "V, S, M",
        "Instantaneous",
        isRitual: false,
        requiresConcentration: false,
        classes: classes);

    private static CompendiumEntryHeader Header(string key, ContentOrigin origin, bool isSrd, Guid? owner = null) => new(
        key,
        CompendiumLanguage.English,
        "Entry",
        OriginalName: null,
        Source: "PHB",
        Page: 1,
        origin,
        isSrd,
        owner,
        DataJson: "{}");
}
