using Caroteka.Domain;
using Caroteka.Domain.Compendium;

namespace Caroteka.Tests.Unit.Compendium;

public class CustomSpellTests
{
    private static readonly Guid Owner = new("0b9f3c62-5d0e-4a51-9a39-0c3f8f0f6d11");
    private static readonly Guid Id = new("019b1a2c-7f00-7abc-8def-0123456789ab");
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_builds_owned_homebrew_with_id_based_key()
    {
        var spell = Spell.CreateCustom(Id, Owner, CompendiumLanguage.Czech, Content(), Now);

        spell.Id.ShouldBe(Id);
        spell.Key.ShouldBe($"custom-{Id:N}|hb:{Owner:D}");
        spell.Language.ShouldBe(CompendiumLanguage.Czech);
        spell.OwnerUserId.ShouldBe(Owner);
        spell.ContentOrigin.ShouldBe(ContentOrigin.Homebrew);
        spell.IsSrd.ShouldBeFalse();
        spell.Source.ShouldBe(Spell.CustomSource);
        spell.Page.ShouldBeNull();
        spell.DataJson.ShouldBe("{}");
        spell.Name.ShouldBe("Měsíční závoj");
        spell.School.ShouldBe("Illusion");
        spell.SchoolToken.ShouldBe("illusion");
        spell.ClassesDisplay.ShouldBe("Kouzelník, Čaroděj");
        spell.Classes.ShouldBeEmpty();
        spell.DamageTypes.ShouldBeEmpty();
        spell.SavingThrows.ShouldBeEmpty();
        spell.DescriptionMd.ShouldBe("Zahalí tě *stříbrné* světlo.");
        spell.UpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Update_keeps_identity_and_refreshes_timestamp()
    {
        var spell = Spell.CreateCustom(Id, Owner, CompendiumLanguage.Czech, Content(), Now);
        var later = Now.AddHours(1);

        spell.UpdateCustom(Content() with { Name = "Sluneční závoj", School = "evocation", Description = null }, later);

        spell.Id.ShouldBe(Id);
        spell.Key.ShouldBe($"custom-{Id:N}|hb:{Owner:D}");
        spell.Name.ShouldBe("Sluneční závoj");
        spell.School.ShouldBe("Evocation");
        spell.DescriptionMd.ShouldBeNull();
        spell.UpdatedAt.ShouldBe(later);
    }

    [Fact]
    public void Timestamp_is_truncated_to_database_precision()
    {
        var spell = Spell.CreateCustom(Id, Owner, CompendiumLanguage.Czech, Content(), Now.AddTicks(1_234_567));

        spell.UpdatedAt.ShouldBe(Now.AddTicks(1_234_560));

        spell.UpdateCustom(Content(), Now.AddTicks(9));

        spell.UpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Official_spell_cannot_be_edited_as_custom()
    {
        var official = new Spell(
            new CompendiumEntryHeader("fireball|phb", "en", "Fireball", null, "PHB", 241, ContentOrigin.Srd, true, null, "{}"),
            3, "Evocation", "evocation", "1 action", "150 feet", "V, S, M", "Instantaneous", false, false);

        Should.Throw<DomainException>(() => official.UpdateCustom(Content(), Now));
    }

    [Theory]
    [InlineData("ILLUSION", "Illusion")]
    [InlineData(" necromancy ", "Necromancy")]
    [InlineData("Abjuration", "Abjuration")]
    public void School_is_matched_case_insensitively(string input, string expected)
    {
        SpellSchools.TryNormalize(input, out var name).ShouldBeTrue();
        name.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Psionic")]
    [InlineData("Iluze")]
    public void Unknown_school_is_rejected(string? school)
    {
        SpellSchools.TryNormalize(school, out _).ShouldBeFalse();
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Owner, "cs", Content() with { School = school! }, Now));
    }

    [Fact]
    public void Content_limits_are_enforced()
    {
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Owner, "cs", Content() with { Name = " " }, Now));
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Owner, "cs", Content() with { Name = new string('a', Spell.CustomNameMaxLength + 1) }, Now));
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Owner, "cs", Content() with { Level = 10 }, Now));
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Owner, "cs", Content() with { Level = -1 }, Now));
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Owner, "cs", Content() with { Range = "" }, Now));
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Owner, "cs", Content() with { Classes = new string('a', Spell.CustomTextMaxLength + 1) }, Now));
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Owner, "cs", Content() with { Description = new string('a', Spell.CustomDescriptionMaxLength + 1) }, Now));
        Spell.CreateCustom(Id, Owner, "cs", Content() with { Name = new string('a', Spell.CustomNameMaxLength) }, Now).Name.Length.ShouldBe(Spell.CustomNameMaxLength);
    }

    [Fact]
    public void Explicit_id_requires_owner_and_non_empty_id()
    {
        Should.Throw<DomainException>(() => Spell.CreateCustom(Guid.Empty, Owner, "cs", Content(), Now));
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Guid.Empty, "cs", Content(), Now));
        Should.Throw<DomainException>(() => Spell.CreateCustom(Id, Owner, "de", Content(), Now));
    }

    private static CustomSpellContent Content() => new(
        Name: "Měsíční závoj",
        Level: 2,
        School: "Illusion",
        CastingTime: "1 akce",
        Range: "Sebe",
        Components: "V, S, M (kapka rosy)",
        Duration: "Soustředění, až 1 minuta",
        Classes: "Kouzelník, Čaroděj",
        IsRitual: false,
        RequiresConcentration: true,
        DamageTypes: null,
        SavingThrow: null,
        Description: "Zahalí tě *stříbrné* světlo.");
}
