using System.Text.Json.Nodes;
using Caroteka.Importer;
using Caroteka.Importer.FiveETools;
using static Caroteka.Tests.Unit.Importer.Json;

namespace Caroteka.Tests.Unit.Importer;

public class ModApplierTests
{
    private const string Monster = """
        {
          "name": "Goblin", "source": "MM", "cr": "5", "str": 8, "dex": 14, "con": 10, "int": 10, "wis": 12, "cha": 8,
          "size": ["S", "H"], "senses": ["darkvision 30 ft."], "skill": { "stealth": "+6" },
          "save": { "dex": "+4", "other": ["x"] }, "hp": { "average": 15, "formula": "2d6" },
          "trait": [{ "name": "Escape", "entries": ["The goblin hides near {@creature goblin|MM}."] }],
          "action": [
            { "name": "Scimitar", "entries": ["{@hit 4} to hit, {@dc 12} save."] },
            { "name": "Shortbow", "entries": ["Ranged."] },
            "plain text"
          ],
          "spellcasting": [{ "name": "Innate", "will": ["light"], "daily": { "1e": ["fog cloud"] }, "spells": { "1": { "slots": 2, "spells": ["shield"] } } }]
        }
        """;

    [Fact]
    public void AppendArr_appends_and_creates_missing_arrays()
    {
        var target = Apply("""{ "action": { "mode": "appendArr", "items": { "name": "Bite" } }, "bonus": { "mode": "appendArr", "items": ["a", "b"] } }""");

        Names(target["action"]).ShouldBe(["Scimitar", "Shortbow", "plain text", "Bite"]);
        Names(target["bonus"]).ShouldBe(["a", "b"]);
    }

    [Fact]
    public void PrependArr_inserts_at_start()
    {
        Names(Apply("""{ "trait": { "mode": "prependArr", "items": { "name": "First" } } }""")["trait"]).ShouldBe(["First", "Escape"]);
    }

    [Fact]
    public void AppendIfNotExistsArr_skips_existing_items()
    {
        var target = Apply("""{ "senses": { "mode": "appendIfNotExistsArr", "items": ["darkvision 30 ft.", "tremorsense 10 ft."] } }""");

        Names(target["senses"]).ShouldBe(["darkvision 30 ft.", "tremorsense 10 ft."]);
    }

    [Theory]
    [InlineData(1, new[] { "Scimitar", "New", "Shortbow", "plain text" })]
    [InlineData(-1, new[] { "Scimitar", "Shortbow", "New", "plain text" })]
    [InlineData(99, new[] { "Scimitar", "Shortbow", "plain text", "New" })]
    public void InsertArr_uses_splice_semantics(int index, string[] expected)
    {
        var target = Apply($$"""{ "action": { "mode": "insertArr", "index": {{index}}, "items": { "name": "New" } } }""");

        Names(target["action"]).ShouldBe(expected);
    }

    [Fact]
    public void ReplaceArr_matches_by_name_string_or_index()
    {
        var target = Apply("""
            { "action": [
              { "mode": "replaceArr", "replace": "Scimitar", "items": [{ "name": "Club" }, { "name": "Rock" }] },
              { "mode": "replaceArr", "replace": "plain text", "items": "other text" },
              { "mode": "replaceArr", "replace": { "index": 0 }, "items": { "name": "Mace" } }
            ] }
            """);

        Names(target["action"]).ShouldBe(["Mace", "Rock", "Shortbow", "other text"]);
    }

    [Fact]
    public void ReplaceArr_fails_when_target_is_missing()
    {
        Should.Throw<ImportException>(() => Apply("""{ "action": { "mode": "replaceArr", "replace": "Nope", "items": { "name": "X" } } }"""));
    }

    [Fact]
    public void RemoveArr_removes_by_name_and_by_item()
    {
        var target = Apply("""
            { "action": [
              { "mode": "removeArr", "names": ["Shortbow"] },
              { "mode": "removeArr", "items": "plain text" }
            ] }
            """);

        Names(target["action"]).ShouldBe(["Scimitar"]);
    }

    [Fact]
    public void RemoveArr_fails_on_missing_name_unless_forced()
    {
        Should.Throw<ImportException>(() => Apply("""{ "action": { "mode": "removeArr", "names": "Nope" } }"""));

        var target = Apply("""{ "action": { "mode": "removeArr", "names": "Nope", "force": true }, "reaction": { "mode": "removeArr", "names": "X", "force": true } }""");
        Names(target["action"]).Length.ShouldBe(3);
    }

    [Fact]
    public void RemoveArr_drops_emptied_array()
    {
        Apply("""{ "trait": { "mode": "removeArr", "names": "Escape" } }""").ContainsKey("trait").ShouldBeFalse();
    }

    [Fact]
    public void RenameArr_renames_entries()
    {
        var target = Apply("""{ "action": { "mode": "renameArr", "renames": [{ "rename": "Scimitar", "with": "Sabre" }] } }""");

        Names(target["action"])[0].ShouldBe("Sabre");
    }

    [Fact]
    public void ReplaceTxt_leaves_tags_untouched_by_default()
    {
        var target = Apply("""{ "trait": { "mode": "replaceTxt", "replace": "goblin", "with": "kobold" } }""");

        target["trait"]![0]!["entries"]![0]!.GetValue<string>().ShouldBe("The kobold hides near {@creature goblin|MM}.");
    }

    [Fact]
    public void ReplaceTxt_tag_insensitive_rewrites_whole_string_with_backreferences()
    {
        var target = Apply("""{ "trait": { "mode": "replaceTxt", "replace": "^(The goblin .*)$", "with": "$1 Always.", "tagInsensitive": true } }""");

        target["trait"]![0]!["entries"]![0]!.GetValue<string>().ShouldBe("The goblin hides near {@creature goblin|MM}. Always.");
    }

    [Fact]
    public void ReplaceTxt_on_all_properties_respects_flags_and_props()
    {
        var target = Apply("""
            { "*": [
              { "mode": "replaceTxt", "replace": "THE GOBLIN", "with": "the imp", "flags": "i" },
              { "mode": "replaceTxt", "replace": "Scimitar", "with": "Sabre", "props": ["name"] },
              { "mode": "replaceTxt", "replace": "plain", "with": "simple" }
            ] }
            """);

        target["trait"]![0]!["entries"]![0]!.GetValue<string>().ShouldStartWith("the imp hides");
        Names(target["action"]).ShouldBe(["Sabre", "Shortbow", "simple text"]);
    }

    [Fact]
    public void Remove_command_deletes_property()
    {
        Apply("""{ "skill": "remove" }""").ContainsKey("skill").ShouldBeFalse();
    }

    [Fact]
    public void Scalar_hit_and_dc_modes_rewrite_tags()
    {
        var target = Apply("""{ "action": [{ "mode": "scalarAddHit", "scalar": -2 }, { "mode": "scalarAddDc", "scalar": -2 }] }""");

        target["action"]![0]!["entries"]![0]!.GetValue<string>().ShouldBe("{@hit 2} to hit, {@dc 10} save.");
    }

    [Fact]
    public void Scalar_prop_modes_adjust_numbers()
    {
        var target = Apply("""
            {
              "save": { "mode": "scalarAddProp", "scalar": -5, "prop": "*" },
              "hp": [
                { "mode": "scalarMultProp", "prop": "average", "scalar": 0.5, "floor": true },
                { "mode": "prefixSuffixStringProp", "prop": "formula", "prefix": "(", "suffix": ") / 2" }
              ]
            }
            """);

        target["save"]!["dex"]!.GetValue<string>().ShouldBe("-1");
        target["save"]!["other"].ShouldBeOfType<JsonArray>();
        target["hp"]!["average"]!.GetValue<int>().ShouldBe(7);
        target["hp"]!["formula"]!.GetValue<string>().ShouldBe("(2d6) / 2");
    }

    [Fact]
    public void Root_modes_add_skills_senses_and_set_props()
    {
        var target = Apply("""
            { "_": [
              { "mode": "addSkills", "skills": { "perception": 1, "stealth": 1 } },
              { "mode": "addSenses", "senses": [{ "type": "darkvision", "range": 60 }, { "type": "blindsight", "range": 10 }] },
              { "mode": "setProp", "prop": "type.type", "value": "fey" },
              { "mode": "maxSize", "max": "M" },
              { "mode": "scalarMultXp", "scalar": 0.5, "floor": true }
            ] }
            """);

        // CR 5 -> proficiency +3; Wisdom 12 -> +1. Stealth keeps the higher existing +6.
        target["skill"]!["perception"]!.GetValue<string>().ShouldBe("+4");
        target["skill"]!["stealth"]!.GetValue<string>().ShouldBe("+6");
        Names(target["senses"]).ShouldBe(["darkvision 60 ft.", "blindsight 10 ft."]);
        target["type"]!["type"]!.GetValue<string>().ShouldBe("fey");
        Names(target["size"]).ShouldBe(["S", "M"]);
        target["cr"]!["xp"]!.GetValue<int>().ShouldBe(900);
    }

    [Fact]
    public void Spell_modes_change_spellcasting()
    {
        var target = Apply("""
            { "_": [
              { "mode": "addSpells", "will": ["mage hand"], "spells": { "1": { "spells": ["sleep"] }, "2": { "slots": 1, "spells": ["blur"] } } },
              { "mode": "removeSpells", "daily": { "1e": ["fog cloud"] } },
              { "mode": "replaceSpells", "spells": { "1": [{ "replace": "shield", "with": ["mage armor", "burning hands"] }] } }
            ] }
            """);

        var spellcasting = target["spellcasting"]![0]!;
        Names(spellcasting["will"]).ShouldBe(["light", "mage hand"]);
        Names(spellcasting["daily"]!["1e"]).ShouldBeEmpty();
        Names(spellcasting["spells"]!["1"]!["spells"]).ShouldBe(["mage armor", "burning hands", "sleep"]);
        Names(spellcasting["spells"]!["2"]!["spells"]).ShouldBe(["blur"]);
    }

    [Theory]
    [InlineData("""{ "action": { "mode": "explodeArr" } }""")]
    [InlineData("""{ "_": { "mode": "addLairs" } }""")]
    [InlineData("""{ "*": { "mode": "appendArr", "items": "x" } }""")]
    [InlineData("""{ "action": "rename" }""")]
    [InlineData("""{ "action": { "items": "x" } }""")]
    public void Unknown_operations_fail(string mods)
    {
        Should.Throw<ImportException>(() => Apply(mods));
    }

    private static JsonObject Apply(string mods)
    {
        var target = Object(Monster);
        ModApplier.Apply(target, Object(mods), "test");
        return target;
    }
}
