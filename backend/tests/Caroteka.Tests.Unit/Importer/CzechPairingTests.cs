using Caroteka.Domain.Compendium;
using Caroteka.Importer;
using Caroteka.Importer.Czech;
using Caroteka.Importer.FiveETools;
using Caroteka.Importer.Mapping;
using Caroteka.Importer.Reporting;

namespace Caroteka.Tests.Unit.Importer;

public class CzechPairingTests
{
    private static readonly FiveEToolsData Data = FiveEToolsData.Load(Json.FixturePath("FiveETools"));

    [Fact]
    public void Pairs_by_original_name_and_source_including_renamed_srd_spells()
    {
        var (rows, report) = Pair(ImportScope.Full, "Czech", CompendiumCategory.Spell);

        var fireball = (SpellRow)rows.Single(row => row.Header.Key == "fireball|phb");
        fireball.Header.Language.ShouldBe(CompendiumLanguage.Czech);
        fireball.Header.Name.ShouldBe("Ohnivá koule");
        fireball.Header.OriginalName.ShouldBe("Fireball");
        fireball.School.ShouldBe("Zaklínání");
        fireball.SchoolToken.ShouldBe("evocation");
        fireball.Level.ShouldBe(3);
        fireball.Classes.ShouldBe(["sorcerer", "wizard"]);
        fireball.Header.DataJson.ShouldContain("Testovací text.");

        // Paired through the SRD name the English record is stored under.
        rows.Single(row => row.Header.Key == "acid-arrow|phb").Header.OriginalName.ShouldBe("Acid Arrow");

        report[CompendiumCategory.Spell].CzechUnpaired.ShouldBe(["Neznámé kouzlo (Unknown Spell|PHB)"]);
    }

    [Fact]
    public void Commercial_translation_is_never_marked_as_srd()
    {
        var (rows, _) = Pair(ImportScope.Full, "Czech", CompendiumCategory.Spell);

        rows.ShouldAllBe(row => !row.Header.IsSrd && row.Header.ContentOrigin == ContentOrigin.Full);
    }

    [Fact]
    public void Srd_translation_pairs_by_5etools_name_and_is_sanitised()
    {
        var (rows, report) = Pair(ImportScope.Srd, "CzechSrd", CompendiumCategory.Spell);

        rows.Select(row => row.Header.Key).ShouldBe(["acid-arrow|phb", "fireball|phb"], ignoreOrder: true);
        rows.ShouldAllBe(row => row.Header.IsSrd && row.Header.ContentOrigin == ContentOrigin.Srd);

        var arrow = rows.Single(row => row.Header.Key == "acid-arrow|phb").Header;
        arrow.OriginalName.ShouldBe("Acid Arrow");
        arrow.DataJson.ShouldNotContain("Melf", Case.Insensitive);
        arrow.DataJson.ShouldContain("\"originalName\":\"Acid Arrow\"");
        arrow.DataJson.ShouldContain("{@spell Acid Arrow|phb|šipka}");
        report[CompendiumCategory.Spell].CzechUnpaired.ShouldBe(["Detekce (Detect Testing|PHB)"]);
    }

    [Fact]
    public void Translates_display_columns_of_other_collections()
    {
        var monster = (MonsterRow)Pair(ImportScope.Full, "Czech", CompendiumCategory.Monster).Rows.Single();
        monster.Size.ShouldBe("Malý");
        monster.Type.ShouldBe("humanoid (goblinoid)");
        monster.Alignment.ShouldBe("neutrální zlo");
        monster.TypeToken.ShouldBe("humanoid");
        monster.ChallengeRating.ShouldBe(0.25m);

        var items = Pair(ImportScope.Full, "Czech", CompendiumCategory.Item).Rows.Cast<ItemRow>().ToDictionary(row => row.Header.Key);
        items["staff-of-testing|dmg"].ItemType.ShouldBe("Hůl");
        items["staff-of-testing|dmg"].Rarity.ShouldBe("velmi vzácná");
        items["staff-of-testing|dmg"].RarityToken.ShouldBe("very rare");
        items["staff-of-testing|dmg"].AttunementRequirement.ShouldBe("vyžaduje sladění kouzelníkem");

        var condition = (ConditionRow)Pair(ImportScope.Full, "Czech", CompendiumCategory.Condition).Rows.Single();
        condition.Header.Key.ShouldBe("blinded|phb");
        condition.ConditionType.ShouldBe("Stav");

        Pair(ImportScope.Full, "Czech", CompendiumCategory.Book).Rows.Single().Header.Name.ShouldBe("Testovací příručka hráče");
    }

    [Fact]
    public void Every_translation_builds_a_valid_domain_entity()
    {
        foreach (var category in Enum.GetValues<CompendiumCategory>())
        {
            foreach (var row in Pair(ImportScope.Full, "Czech", category).Rows)
            {
                row.Create().Language.ShouldBe(CompendiumLanguage.Czech);
            }
        }
    }

    private static (List<ICompendiumRow> Rows, ImportReport Report) Pair(ImportScope scope, string czechDirectory, CompendiumCategory category)
    {
        var report = new ImportReport();
        var pipeline = new EnglishPipeline(Data, scope, report);
        var english = pipeline.Build(category);
        var czech = CzechData.Load(Json.FixturePath(czechDirectory), requireAll: scope == ImportScope.Full);
        return (CzechPairing.Build(category, english, czech.Entries[category], scope == ImportScope.Srd, pipeline.SrdReferences, report), report);
    }
}
