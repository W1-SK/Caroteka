using System.Text.Json.Nodes;
using Caroteka.Domain.Compendium;
using static Caroteka.Importer.Mapping.FiveEText;

namespace Caroteka.Importer.Markdown;

// Builds description_md from the stored data_json. Pure: the same document, language, SRD flag and link
// index always give the same text, so a re-import or a re-render leaves unchanged records untouched.
// Stat block numbers already exposed as columns (AC, HP, abilities, casting time, ...) are not repeated.
internal sealed class DescriptionRenderer(LinkIndex links)
{
    public string? Render(
        CompendiumCategory category,
        JsonObject data,
        string language,
        bool isSrd,
        Action<string>? onNonSrdReference = null)
    {
        var writer = new MarkdownWriter(links, language, isSrd, onNonSrdReference);
        var blocks = new List<string>();

        writer.Blocks(data["entries"], 0, blocks);
        switch (category)
        {
            case CompendiumCategory.Spell:
                HigherLevels(writer, data["entriesHigherLevel"], blocks);
                break;
            case CompendiumCategory.Monster:
                MonsterSections(writer, data, blocks);
                break;
            case CompendiumCategory.Item:
                writer.Blocks(data["additionalEntries"], 0, blocks);
                break;
        }

        var markdown = string.Join("\n\n", blocks).Trim();
        return markdown.Length == 0 ? null : markdown;
    }

    private static void HigherLevels(MarkdownWriter writer, JsonNode? node, List<string> blocks)
    {
        var content = new List<string>();
        foreach (var entry in node as JsonArray ?? [])
        {
            // The block carries its own "At Higher Levels" name; the heading is localized instead.
            writer.Blocks(entry is JsonObject obj && obj["entries"] is { } entries ? entries : entry, 0, content);
        }

        if (content.Count > 0)
        {
            writer.Heading(blocks, 2, writer.Labels.AtHigherLevels);
            blocks.AddRange(content);
        }
    }

    private static void MonsterSections(MarkdownWriter writer, JsonObject data, List<string> blocks)
    {
        var labels = writer.Labels;
        (string Property, string Heading)[] sections =
        [
            ("trait", labels.SpecialTraits),
            ("action", labels.Actions),
            ("bonus", labels.BonusActions),
            ("reaction", labels.Reactions),
            ("legendary", labels.LegendaryActions),
        ];

        var spellcasting = (data["spellcasting"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .ToLookup(entry => String(entry["displayAs"]) ?? "trait", StringComparer.Ordinal);

        foreach (var (property, heading) in sections)
        {
            var content = new List<string>();
            if (property == "legendary")
            {
                writer.Blocks(data["legendaryHeader"], 0, content);
            }

            foreach (var entry in data[property] as JsonArray ?? [])
            {
                if (entry is JsonObject obj && String(obj["type"]) is null or "entries" or "item")
                {
                    writer.RunIn(content, String(obj["name"]), obj["entries"] ?? obj["entry"], 0);
                }
                else
                {
                    writer.Blocks(entry, 0, content);
                }
            }

            foreach (var entry in spellcasting[property])
            {
                writer.Blocks(entry, 0, content);
            }

            if (content.Count > 0)
            {
                writer.Heading(blocks, 2, heading);
                blocks.AddRange(content);
            }
        }
    }
}
