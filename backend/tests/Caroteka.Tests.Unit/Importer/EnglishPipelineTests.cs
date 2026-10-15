using Caroteka.Domain.Compendium;
using Caroteka.Importer;
using Caroteka.Importer.FiveETools;
using Caroteka.Importer.Mapping;
using Caroteka.Importer.Reporting;

namespace Caroteka.Tests.Unit.Importer;

public class EnglishPipelineTests
{
    private static readonly FiveEToolsData Data = FiveEToolsData.Load(Json.FixturePath("FiveETools"));

    [Fact]
    public void Full_scope_builds_fixture_without_failures()
    {
        var (_, report) = Build(ImportScope.Full);

        report.HasFailures.ShouldBeFalse(report.Render(dryRun: true));
    }

    [Fact]
    public void Excludes_revised_edition_by_own_source_by_chain_and_by_flag()
    {
        var (entries, report) = Build(ImportScope.Full);

        var skipped = report[CompendiumCategory.Monster].Skipped[EnglishPipeline.RevisedEdition];
        skipped.ShouldBe(["Modern Goblin|XMM", "Modern Goblin Copy|TST"], ignoreOrder: true);
        report[CompendiumCategory.Class].Skipped[EnglishPipeline.RevisedEdition].ShouldBe(["Wizard|XPHB"]);
        report[CompendiumCategory.Adventure].Skipped[EnglishPipeline.RevisedEdition].ShouldBe(["Revised Delve|RDV"]);
        entries[CompendiumCategory.Spell].ShouldNotContain(e => e.Row.Header.Source == "XPHB");
    }

    [Fact]
    public void Skips_monsters_without_statblock_with_reason()
    {
        var (_, report) = Build(ImportScope.Full);

        report[CompendiumCategory.Monster].Skipped[MonsterMapping.NoStatblock].ShouldBe(["Storyteller|TST"]);
    }

    [Fact]
    public void Versions_get_unique_deterministic_keys()
    {
        var (entries, _) = Build(ImportScope.Full);
        var keys = entries[CompendiumCategory.Monster].Select(e => e.Row.Header.Key).ToList();

        keys.ShouldBeUnique();
        keys.ShouldContain("dire-wolf|mm");
        keys.ShouldContain("dire-wolf-variant|mm");
        keys.ShouldContain("test-dragon-ancient|mm");
        keys.ShouldContain("elemental-spirit-fire|mm");
        keys.ShouldContain("elemental-spirit-cold|mm");

        var (again, _) = Build(ImportScope.Full);
        again[CompendiumCategory.Monster].Select(e => e.Row.Id).ShouldBe(entries[CompendiumCategory.Monster].Select(e => e.Row.Id));
    }

    [Fact]
    public void Challenge_rating_object_uses_cr_and_missing_rating_is_null()
    {
        var monsters = Rows<MonsterRow>(ImportScope.Full, CompendiumCategory.Monster);

        monsters["test-dragon|mm"].ChallengeRating.ShouldBe(10m);
        monsters["test-dragon-ancient|mm"].ChallengeRating.ShouldBe(17m);
        monsters["goblin|mm"].ChallengeRating.ShouldBe(0.25m);
        monsters["goblin|mm"].ChallengeRatingDisplay.ShouldBe("1/4");
        monsters["elemental-spirit|mm"].ChallengeRating.ShouldBeNull();
        monsters["mystery-beast|mm"].ChallengeRating.ShouldBeNull();
        monsters["mystery-beast|mm"].Create().ShouldBeOfType<Monster>().ChallengeRatingDisplay.ShouldBe(Monster.UnratedDisplay);
    }

    [Fact]
    public void Copied_monsters_apply_mods_and_templates()
    {
        var monsters = Rows<MonsterRow>(ImportScope.Full, CompendiumCategory.Monster);

        var warlord = monsters["goblin-warlord|tst"];
        warlord.TypeToken.ShouldBe("humanoid");
        warlord.Type.ShouldBe("Humanoid (test)");
        warlord.ChallengeRating.ShouldBe(1m);
        warlord.Senses.ShouldBe("darkvision 60 ft., passive Perception 9");
        warlord.Header.DataJson.ShouldContain("\"Warlord\"");
        warlord.Header.DataJson.ShouldContain("the chief moves");
        warlord.Header.IsSrd.ShouldBeFalse();
        monsters["fey-goblin|tst"].TypeToken.ShouldBe("fey");
    }

    [Fact]
    public void Srd_alias_becomes_name_and_key()
    {
        var spells = Rows<SpellRow>(ImportScope.Full, CompendiumCategory.Spell);

        var arrow = spells["acid-arrow|phb"];
        arrow.Header.Name.ShouldBe("Acid Arrow");
        arrow.Header.ContentOrigin.ShouldBe(ContentOrigin.Srd);
        arrow.Header.IsSrd.ShouldBeTrue();
        spells["detect-testing|phb"].Header.ContentOrigin.ShouldBe(ContentOrigin.Full);
    }

    [Fact]
    public void Srd_scope_keeps_only_srd_records_without_product_names()
    {
        var (entries, report) = Build(ImportScope.Srd);

        entries.Values.SelectMany(list => list).ShouldAllBe(e => e.Row.Header.IsSrd);
        report[CompendiumCategory.Spell].Skipped[EnglishPipeline.NotSrd].ShouldBe(["Detect Testing|PHB"]);

        var arrow = entries[CompendiumCategory.Spell].Single(e => e.Row.Header.Key == "acid-arrow|phb");
        arrow.Row.Header.OriginalName.ShouldBeNull();
        arrow.Row.Header.DataJson.ShouldNotContain("Melf");
        entries[CompendiumCategory.Book].ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Srd_rows_are_sanitised_in_every_scope(bool srdScope)
    {
        var (entries, report) = Build(srdScope ? ImportScope.Srd : ImportScope.Full);
        var spells = entries[CompendiumCategory.Spell].ToDictionary(e => e.Row.Header.Key, e => e.Row.Header);

        // The renamed 5e.tools name is not SRD text and must not reach a column, the document or a link.
        spells["acid-arrow|phb"].OriginalName.ShouldBeNull();
        spells["acid-arrow|phb"].DataJson.ShouldNotContain("Melf");
        spells["acid-arrow|phb"].DataJson.ShouldContain("\"name\":\"Acid Arrow\"");

        var fireball = spells["fireball|phb"].DataJson;
        fireball.ShouldContain("{@spell Acid Arrow}");
        fireball.ShouldContain("{@creature Goblin|mm|goblins}");
        fireball.ShouldNotContain("Melf", Case.Insensitive);

        // A reference to content outside the SRD cannot be renamed; it is reported for review.
        fireball.ShouldContain("{@spell detect testing}");
        report.NonSrdReferences.ShouldContain("spell: detect testing|PHB");
    }

    [Fact]
    public void Non_srd_rows_keep_their_text()
    {
        var spells = Rows<SpellRow>(ImportScope.Full, CompendiumCategory.Spell);

        spells["detect-testing|phb"].Header.DataJson.ShouldContain("\"name\":\"Detect Testing\"");
    }

    [Fact]
    public void Srd_scope_limits_spell_classes_to_srd_classes()
    {
        Rows<SpellRow>(ImportScope.Full, CompendiumCategory.Spell)["acid-arrow|phb"].Classes.ShouldBe(["artificer", "cleric", "wizard"]);

        // Artificer (non-SRD book) and the classVariant list are dropped; the fixture's only SRD class is the wizard.
        var srd = Rows<SpellRow>(ImportScope.Srd, CompendiumCategory.Spell);
        srd["acid-arrow|phb"].Classes.ShouldBe(["wizard"]);
        srd["fireball|phb"].Classes.ShouldBe(["wizard"]);
    }

    [Fact]
    public void Spell_classes_skip_revised_lists()
    {
        var spells = Rows<SpellRow>(ImportScope.Full, CompendiumCategory.Spell);

        spells["fireball|phb"].Classes.ShouldBe(["sorcerer", "wizard"]);
        spells["detect-testing|phb"].Classes.ShouldBe(["cleric", "ranger"]);
        spells["detect-testing|phb"].IsRitual.ShouldBeTrue();
        spells["detect-testing|phb"].RequiresConcentration.ShouldBeTrue();
        spells["detect-testing|phb"].Duration.ShouldBe("Concentration, up to 10 minutes");
    }

    [Fact]
    public void Maps_other_collections()
    {
        var items = Rows<ItemRow>(ImportScope.Full, CompendiumCategory.Item);
        items["staff-of-testing|dmg"].ItemType.ShouldBe("Staff");
        items["staff-of-testing|dmg"].RarityToken.ShouldBe("very rare");
        items["staff-of-testing|dmg"].AttunementRequirement.ShouldBe("by a wizard");
        items["longsword|phb"].Damage.ShouldBe("1d8 slashing");
        items["shiny-potion|tst"].Header.IsSrd.ShouldBeFalse();

        Rows<ClassRow>(ImportScope.Full, CompendiumCategory.Class)["wizard|phb"].PrimaryAbility.ShouldBe("Intelligence");
        Rows<ConditionRow>(ImportScope.Full, CompendiumCategory.Condition)["sight-rot|dmg"].ConditionTypeToken.ShouldBe("disease");
        Rows<FeatRow>(ImportScope.Full, CompendiumCategory.Feat)["grappler|phb"].Prerequisite.ShouldBe("Strength 13");
        Rows<AdventureRow>(ImportScope.Full, CompendiumCategory.Adventure)["test-caverns|tcv"].MaxLevel.ShouldBe(5);
    }

    [Fact]
    public void Every_row_builds_a_valid_domain_entity()
    {
        var (entries, _) = Build(ImportScope.Full);

        foreach (var entry in entries.Values.SelectMany(list => list))
        {
            entry.Row.Create().Id.ShouldBe(entry.Row.Id);
        }
    }

    private static (Dictionary<CompendiumCategory, List<EnglishEntry>> Entries, ImportReport Report) Build(ImportScope scope)
    {
        var report = new ImportReport();
        var pipeline = new EnglishPipeline(Data, scope, report);
        var entries = Enum.GetValues<CompendiumCategory>().ToDictionary(category => category, pipeline.Build);
        return (entries, report);
    }

    private static Dictionary<string, TRow> Rows<TRow>(ImportScope scope, CompendiumCategory category)
        where TRow : ICompendiumRow =>
        Build(scope).Entries[category].ToDictionary(e => e.Row.Header.Key, e => (TRow)e.Row);
}
