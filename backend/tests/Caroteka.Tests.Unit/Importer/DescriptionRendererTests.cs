using Caroteka.Api.Features.Compendium.Search;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.Markdown;

namespace Caroteka.Tests.Unit.Importer;

public class DescriptionRendererTests
{
    private static readonly Guid Owner = new("5f0c4c4e-8d7b-4c43-9d55-1a2b3c4d5e6f");

    private static readonly LinkIndex Links = new(
    [
        new(CompendiumCategory.Spell, "fireball|phb", "en", IsSrd: true, "PHB"),
        new(CompendiumCategory.Spell, "fireball|phb", "cs", IsSrd: false, "PHB"),
        new(CompendiumCategory.Spell, "acid-arrow|phb", "en", IsSrd: true, "PHB"),
        new(CompendiumCategory.Spell, "detect-testing|phb", "en", IsSrd: false, "PHB"),
        new(CompendiumCategory.Spell, CompendiumKey.ForHomebrew("blast", Owner), "en", IsSrd: false, "HB"),
        new(CompendiumCategory.Monster, "goblin|mm", "en", IsSrd: true, "MM"),
        new(CompendiumCategory.Condition, "frightened|phb", "en", IsSrd: true, "PHB"),
        new(CompendiumCategory.Condition, "frightened|phb", "cs", IsSrd: true, "PHB"),
        new(CompendiumCategory.Book, "player-s-handbook|phb", "en", IsSrd: false, "PHB"),
    ]);

    private static readonly DescriptionRenderer Renderer = new(Links);

    [Fact]
    public void Named_entries_become_nested_headings()
    {
        var markdown = RenderEntries("""
            ["First.", {"type": "entries", "name": "Sub", "entries": ["Inner.", {"type": "section", "name": "Deep", "entries": ["Text."]}]}]
            """);

        markdown.ShouldBe("First.\n\n### Sub\n\nInner.\n\n#### Deep\n\nText.");
    }

    [Fact]
    public void List_renders_plain_and_named_items()
    {
        var markdown = RenderEntries("""
            [{"type": "list", "items": ["One", {"type": "item", "name": "Two", "entry": "Second."},
                {"type": "list", "items": ["Nested"]}]}]
            """);

        markdown.ShouldBe("- One\n- **Two.** Second.\n- - Nested");
    }

    [Fact]
    public void Table_renders_as_gfm_with_caption_labels_and_roll_cells()
    {
        var markdown = RenderEntries("""
            [{"type": "table", "caption": "Effects", "colLabels": ["d6", "Effect"],
              "rows": [[{"type": "cell", "roll": {"min": 1, "max": 3}}, "Low"], [{"type": "cell", "roll": {"exact": 4}}, "High | odd"], [5]]}]
            """);

        markdown.ShouldBe("**Effects**\n\n| d6 | Effect |\n| --- | --- |\n| 1–3 | Low |\n| 4 | High \\| odd |\n| 5 | |");
    }

    [Fact]
    public void Table_without_labels_gets_an_empty_header_row()
    {
        RenderEntries("""[{"type": "table", "rows": [["a", "b"]]}]""").ShouldBe("| | |\n| --- | --- |\n| a | b |");
    }

    [Fact]
    public void Inset_and_quote_render_as_blockquotes()
    {
        var markdown = RenderEntries("""
            [{"type": "inset", "name": "Note", "entries": ["One.", "Two."]}, {"type": "quote", "entries": ["Words."], "by": "Someone"}]
            """);

        markdown.ShouldBe("> **Note**\n>\n> One.\n>\n> Two.\n\n> Words.\n>\n> — Someone");
    }

    [Fact]
    public void Formatting_and_dice_tags_render_their_display_text()
    {
        var markdown = RenderEntries("""
            ["{@b Bold} {@bold B2} {@i it} {@italic I2} {@damage 2d6 + 3} {@dice 1d20+5} {@dice 1d4|one die} {@dc 15} {@hit 4} {@hit -1} {@chance 25} {@scaledamage 8d6|3-9|1d6} {@scaledice 1d6|1-9|1d6|psi|extra die} {@recharge 5} {@recharge}"]
            """);

        markdown.ShouldBe("**Bold** **B2** *it* *I2* 2d6 + 3 1d20+5 one die DC 15 +4 -1 25 percent 1d6 extra die (Recharge 5–6) (Recharge 6)");
    }

    [Fact]
    public void Czech_record_localizes_dice_and_difficulty_class()
    {
        var markdown = Renderer.Render(
            CompendiumCategory.Spell,
            Json.Object("""{"entries": ["{@damage 8d6}, {@dice 1d20+5}, {@dc 15}, {@chance 25}, {@scaledamage 8d6|3-9|1d6}. Hoď d20 a 2d4 proti DC 12, ne 3d."]}"""),
            CompendiumLanguage.Czech,
            isSrd: false);

        markdown.ShouldBe("8k6, 1k20+5, SO 15, 25 %, 1k6. Hoď k20 a 2k4 proti SO 12, ne 3d.");
    }

    [Fact]
    public void Monster_attack_tags_render_stat_block_labels()
    {
        RenderEntries("""["{@atk mw} {@hit 4} to hit. {@h}5 ({@damage 1d6 + 2}). {@atk mw,rw} {@atk rs}"]""")
            .ShouldBe("*Melee Weapon Attack:* +4 to hit. *Hit:* 5 (1d6 + 2). *Melee or Ranged Weapon Attack:* *Ranged Spell Attack:*");
    }

    [Theory]
    [InlineData("{@variantrule Falling|XGE|falls}", "falls")]
    [InlineData("{@quickref Cover||3||half cover}", "half cover")]
    [InlineData("{@quickref difficult terrain||3}", "difficult terrain")]
    [InlineData("{@filter shown text|spells|level=1}", "shown text")]
    [InlineData("{@sense darkvision}", "darkvision")]
    [InlineData("{@skill Perception}", "Perception")]
    [InlineData("{@note {@b inner}}", "**inner**")]
    public void Unknown_tags_render_their_display_text(string text, string expected)
    {
        RenderEntries($"[\"{text}\"]").ShouldBe(expected);
    }

    [Fact]
    public void Plain_text_escapes_markdown_syntax()
    {
        RenderEntries("""["Use *stars*, _under_, [brackets], <b>tags</b>, `code` & a|pipe."]""")
            .ShouldBe(@"Use \*stars\*, \_under\_, \[brackets\], \<b\>tags\</b\>, \`code\` \& a\|pipe.");
    }

    [Theory]
    [InlineData("# not a heading", @"\# not a heading")]
    [InlineData("> not a quote", @"\> not a quote")]
    [InlineData("- not a list", @"\- not a list")]
    [InlineData("1. not a list", @"1\. not a list")]
    [InlineData("10 feet", "10 feet")]
    public void Block_markers_at_line_start_are_escaped(string text, string expected)
    {
        RenderEntries($"[\"{text}\"]").ShouldBe(expected);
    }

    [Fact]
    public void Reference_links_use_collection_segment_and_deterministic_id()
    {
        var markdown = RenderEntries("""["{@spell fireball}, {@creature goblin|mm|goblins} and {@condition frightened}."]""");

        markdown.ShouldBe(
            $"[fireball](/spells/{Id(CompendiumCategory.Spell, "fireball|phb", "en")}), " +
            $"[goblins](/monsters/{Id(CompendiumCategory.Monster, "goblin|mm", "en")}) and " +
            $"[frightened](/conditions/{Id(CompendiumCategory.Condition, "frightened|phb", "en")}).");
    }

    [Fact]
    public void Full_record_links_to_non_srd_target()
    {
        RenderEntries("""["{@spell detect testing}"]""")
            .ShouldBe($"[detect testing](/spells/{Id(CompendiumCategory.Spell, "detect-testing|phb", "en")})");
    }

    [Fact]
    public void Srd_record_renders_non_srd_and_missing_targets_as_plain_text_and_reports_them()
    {
        var reported = new List<string>();

        var markdown = Renderer.Render(
            CompendiumCategory.Spell,
            Json.Object("""{"entries": ["{@spell detect testing}, {@spell wish|phb|a wish} and {@book the handbook|phb|1}."]}"""),
            CompendiumLanguage.English,
            isSrd: true,
            reported.Add);

        markdown.ShouldBe("detect testing, a wish and the handbook.");
        reported.ShouldBe(["spell: detect testing|PHB", "spell: wish|PHB", "book: PHB"]);
    }

    [Fact]
    public void Full_record_with_missing_target_is_plain_text_and_not_reported()
    {
        var reported = new List<string>();

        Renderer.Render(CompendiumCategory.Spell, Json.Object("""{"entries": ["{@spell wish}"]}"""), "en", isSrd: false, reported.Add)
            .ShouldBe("wish");
        reported.ShouldBeEmpty();
    }

    [Fact]
    public void Book_and_adventure_tags_resolve_by_code()
    {
        RenderEntries("""["See {@book the handbook|PHB|2|Races}."]""")
            .ShouldBe($"See [the handbook](/books/{Id(CompendiumCategory.Book, "player-s-handbook|phb", "en")}).");
    }

    [Fact]
    public void Czech_record_prefers_czech_target_and_falls_back_to_english()
    {
        var markdown = Renderer.Render(
            CompendiumCategory.Spell,
            Json.Object("""{"entries": ["{@spell fireball|phb|ohnivá koule}, {@spell acid arrow|phb|kyselinová střela}"]}"""),
            CompendiumLanguage.Czech,
            isSrd: false);

        markdown.ShouldBe(
            $"[ohnivá koule](/spells/{Id(CompendiumCategory.Spell, "fireball|phb", "cs")}), " +
            $"[kyselinová střela](/spells/{Id(CompendiumCategory.Spell, "acid-arrow|phb", "en")})");
    }

    [Fact]
    public void Czech_srd_record_skips_non_srd_czech_target_for_the_english_srd_one()
    {
        var markdown = Renderer.Render(
            CompendiumCategory.Spell,
            Json.Object("""{"entries": ["{@spell fireball|phb|ohnivá koule}, {@condition frightened|phb|vyděšený}"]}"""),
            CompendiumLanguage.Czech,
            isSrd: true);

        markdown.ShouldBe(
            $"[ohnivá koule](/spells/{Id(CompendiumCategory.Spell, "fireball|phb", "en")}), " +
            $"[vyděšený](/conditions/{Id(CompendiumCategory.Condition, "frightened|phb", "cs")})");
    }

    [Fact]
    public void Homebrew_is_never_a_link_target()
    {
        Links.Resolve(CompendiumCategory.Spell, CompendiumKey.ForHomebrew("blast", Owner), "en", srdOnly: false).ShouldBeNull();
    }

    [Fact]
    public void Spell_renders_higher_levels_under_localized_heading()
    {
        const string spell = """
            {"entries": ["Boom."], "entriesHigherLevel": [{"type": "entries", "name": "At Higher Levels", "entries": ["More {@damage 1d6}."]}]}
            """;

        Renderer.Render(CompendiumCategory.Spell, Json.Object(spell), "en", isSrd: false)
            .ShouldBe("Boom.\n\n## At Higher Levels\n\nMore 1d6.");
        Renderer.Render(CompendiumCategory.Spell, Json.Object(spell), "cs", isSrd: false)
            .ShouldBe("Boom.\n\n## Na vyšších úrovních\n\nMore 1k6.");
    }

    [Fact]
    public void Monster_renders_stat_block_sections_with_run_in_names()
    {
        var monster = Json.Object("""
            {
              "name": "Goblin", "ac": [15], "hp": {"average": 7, "formula": "2d6"},
              "trait": [{"name": "Nimble Escape", "entries": ["Disengage or Hide as a bonus action."]}],
              "action": [{"name": "Scimitar", "entries": ["{@atk mw} {@hit 4} to hit. {@h}5 ({@damage 1d6 + 2}) slashing damage."]}],
              "bonus": [{"name": "Dash", "entries": ["Moves."]}],
              "reaction": [{"name": "Parry", "entries": ["Adds 2 to its AC.", "Second paragraph."]}],
              "legendaryHeader": ["The goblin can take 1 legendary action."],
              "legendary": [{"name": "Attack", "entries": ["Makes one attack."]}]
            }
            """);

        Renderer.Render(CompendiumCategory.Monster, monster, "en", isSrd: true).ShouldBe("""
            ## Special Traits

            ***Nimble Escape.*** Disengage or Hide as a bonus action.

            ## Actions

            ***Scimitar.*** *Melee Weapon Attack:* +4 to hit. *Hit:* 5 (1d6 + 2) slashing damage.

            ## Bonus Actions

            ***Dash.*** Moves.

            ## Reactions

            ***Parry.*** Adds 2 to its AC.

            Second paragraph.

            ## Legendary Actions

            The goblin can take 1 legendary action.

            ***Attack.*** Makes one attack.
            """.ReplaceLineEndings("\n"));
        Renderer.Render(CompendiumCategory.Monster, monster, "cs", isSrd: true)!
            .ShouldContain("## Zvláštní vlastnosti\n\n***Nimble Escape.***");
    }

    [Fact]
    public void Czech_monster_headings_are_localized()
    {
        var markdown = Renderer.Render(
            CompendiumCategory.Monster,
            Json.Object("""{"entries": ["Testovací goblin."], "action": [{"name": "Šavle", "entries": ["{@atk mw} {@hit 4}, {@h}5 ({@damage 1d6 + 2})."]}], "bonus": [{"name": "Úskok", "entries": ["Ano."]}], "reaction": [{"name": "Kryt", "entries": ["Ano."]}], "legendary": [{"name": "Útok", "entries": ["Ano."]}]}"""),
            CompendiumLanguage.Czech,
            isSrd: false)!;

        markdown.ShouldStartWith("Testovací goblin.\n\n## Akce\n\n***Šavle.*** *Útok na blízko zbraní:* +4, *Zásah:* 5 (1k6 + 2).");
        markdown.ShouldContain("## Bonusové akce");
        markdown.ShouldContain("## Reakce");
        markdown.ShouldContain("## Legendární akce");
    }

    [Fact]
    public void Monster_spellcasting_lists_spells_by_frequency_and_level()
    {
        var monster = Json.Object("""
            {"spellcasting": [{"type": "spellcasting", "name": "Spellcasting", "headerEntries": ["The mage casts spells."],
              "will": ["{@spell fireball}"], "daily": {"1": ["{@spell acid arrow}"], "3e": ["{@spell detect testing}", "{@spell wish}"]},
              "spells": {"1": {"slots": 1, "spells": ["{@spell wish}"]}, "0": {"spells": ["{@spell light}"]}, "3": {"slots": 3, "spells": ["{@spell fireball}"]}},
              "footerEntries": ["Footer."]}]}
            """);

        var fireball = Id(CompendiumCategory.Spell, "fireball|phb", "en");
        Renderer.Render(CompendiumCategory.Monster, monster, "en", isSrd: false).ShouldBe(
            "## Special Traits\n\n***Spellcasting.*** The mage casts spells.\n\n" +
            $"- At will: [fireball](/spells/{fireball})\n" +
            $"- 3/day each: [detect testing](/spells/{Id(CompendiumCategory.Spell, "detect-testing|phb", "en")}), wish\n" +
            $"- 1/day: [acid arrow](/spells/{Id(CompendiumCategory.Spell, "acid-arrow|phb", "en")})\n" +
            "- Cantrips (at will): light\n" +
            "- 1st level (1 slot): wish\n" +
            $"- 3rd level (3 slots): [fireball](/spells/{fireball})\n\n" +
            "Footer.");
    }

    [Fact]
    public void Item_appends_additional_entries()
    {
        Renderer.Render(CompendiumCategory.Item, Json.Object("""{"entries": ["Main."], "additionalEntries": ["Extra."]}"""), "en", isSrd: false)
            .ShouldBe("Main.\n\nExtra.");
    }

    [Theory]
    [InlineData(CompendiumCategory.Book, """{"name": "Handbook", "contents": [{"name": "Intro"}]}""")]
    [InlineData(CompendiumCategory.Adventure, """{"name": "Delve", "contents": [{"name": "Part 1"}]}""")]
    [InlineData(CompendiumCategory.Item, """{"name": "Rope", "weight": 10}""")]
    [InlineData(CompendiumCategory.Condition, """{"name": "Empty", "entries": []}""")]
    public void Record_without_prose_has_no_description(CompendiumCategory category, string json)
    {
        Renderer.Render(category, Json.Object(json), "en", isSrd: false).ShouldBeNull();
    }

    [Fact]
    public void Book_with_entries_renders_them()
    {
        Renderer.Render(CompendiumCategory.Book, Json.Object("""{"entries": ["Summary."]}"""), "en", isSrd: false).ShouldBe("Summary.");
    }

    [Fact]
    public void Output_does_not_depend_on_property_order()
    {
        var first = Renderer.Render(CompendiumCategory.Monster, Json.Object("""{"trait": [{"name": "A", "entries": ["x"]}], "action": [{"name": "B", "entries": ["y"]}]}"""), "en", isSrd: false);
        var second = Renderer.Render(CompendiumCategory.Monster, Json.Object("""{"action": [{"entries": ["y"], "name": "B"}], "trait": [{"entries": ["x"], "name": "A"}]}"""), "en", isSrd: false);

        second.ShouldBe(first);
    }

    [Fact]
    public void Route_segments_match_search_categories()
    {
        Enum.GetValues<CompendiumCategory>().Select(MarkdownWriter.RouteSegment).ShouldBe(SearchFilters.Categories);
    }

    private static string? RenderEntries(string entries) =>
        Renderer.Render(CompendiumCategory.Spell, Json.Object($$"""{"entries": {{entries}}}"""), CompendiumLanguage.English, isSrd: false);

    private static Guid Id(CompendiumCategory category, string key, string language) => CompendiumId.Create(category, key, language);
}
