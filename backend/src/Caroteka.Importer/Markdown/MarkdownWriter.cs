using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static Caroteka.Importer.Mapping.FiveEText;

namespace Caroteka.Importer.Markdown;

// Renders one record: 5e.tools entry blocks to CommonMark/GFM blocks, which are joined by blank lines.
internal sealed partial class MarkdownWriter(LinkIndex links, string language, bool isSrd, Action<string>? onNonSrdReference)
{
    private const int MaxHeadingLevel = 6;

    private readonly LinkIndex _links = links;
    private readonly string _language = language;
    private readonly bool _isSrd = isSrd;
    private readonly Action<string>? _onNonSrdReference = onNonSrdReference;
    private readonly MarkdownLabels _labels = MarkdownLabels.For(language);

    public MarkdownLabels Labels => _labels;

    public void Blocks(JsonNode? node, int depth, List<string> output)
    {
        switch (node)
        {
            case JsonArray array:
                foreach (var child in array)
                {
                    Blocks(child, depth, output);
                }

                break;
            case JsonObject obj:
                Block(obj, depth, output);
                break;
            case JsonValue value when Scalar(value) is { } text:
                AddParagraph(output, Inline(text));
                break;
        }
    }

    public void Heading(List<string> output, int level, string text) =>
        output.Add(new string('#', Math.Min(level, MaxHeadingLevel)) + " " + Inline(text).Trim());

    // "***Name.*** first paragraph", the way stat blocks and list items introduce a named entry.
    public void RunIn(List<string> output, string? name, JsonNode? contents, int depth, string marker = "***")
    {
        var nodes = contents switch
        {
            JsonArray array => array.ToList(),
            null => [],
            var single => [single],
        };

        var start = 0;
        var title = name is null ? string.Empty : Inline(name).Trim().TrimEnd('.', ':');
        if (title.Length > 0)
        {
            var label = $"{marker}{title}.{marker}";
            if (nodes.Count > 0 && nodes[0] is JsonValue value && Scalar(value) is { } first)
            {
                AddParagraph(output, label + " " + Inline(first).Trim());
                start = 1;
            }
            else
            {
                output.Add(label);
            }
        }

        for (var i = start; i < nodes.Count; i++)
        {
            Blocks(nodes[i], depth, output);
        }
    }

    private void Block(JsonObject obj, int depth, List<string> output)
    {
        var name = String(obj["name"]);
        switch (String(obj["type"]) ?? "entries")
        {
            case "list":
                List(obj, depth, output);
                break;
            case "table":
                Table(obj, output);
                break;
            case "inset" or "insetReadaloud" or "quote" or "variant" or "variantInner" or "variantSub":
                Quote(obj, depth, output);
                break;
            case "item" or "itemSub" or "itemSpell":
                RunIn(output, name, obj["entry"] ?? obj["entries"], depth, "**");
                break;
            case "inline" or "inlineBlock":
                AddParagraph(output, string.Concat((obj["entries"] as JsonArray ?? []).Select(InlineNode)));
                break;
            case "abilityDc":
                AddParagraph(output, $"**{Inline(name ?? string.Empty)} save DC** = 8 + your proficiency bonus + your {AbilityList(obj)} modifier");
                break;
            case "abilityAttackMod":
                AddParagraph(output, $"**{Inline(name ?? string.Empty)} attack modifier** = your proficiency bonus + your {AbilityList(obj)} modifier");
                break;
            case "spellcasting":
                Spellcasting(obj, depth, output);
                break;
            case "hr":
                output.Add("---");
                break;
            case "image" or "gallery" or "statblock" or "statblockInline" or "flowchart"
                or "refClassFeature" or "refSubclassFeature" or "refOptionalfeature" or "refFeat":
                break;
            default:
                if (name is not null && obj["entries"] is not null)
                {
                    Heading(output, depth + 3, name);
                }

                Blocks(obj["entries"] ?? obj["entry"], depth + 1, output);
                break;
        }
    }

    private void List(JsonObject list, int depth, List<string> output)
    {
        var lines = new List<string>();
        foreach (var item in list["items"] as JsonArray ?? [])
        {
            var blocks = new List<string>();
            if (item is JsonObject obj && String(obj["type"]) is "item" or "itemSub" or "itemSpell")
            {
                RunIn(blocks, String(obj["name"]), obj["entry"] ?? obj["entries"], depth + 1, "**");
            }
            else
            {
                Blocks(item, depth + 1, blocks);
            }

            if (blocks.Count > 0)
            {
                lines.Add(Prefix(string.Join("\n\n", blocks), "- ", "  "));
            }
        }

        if (lines.Count > 0)
        {
            output.Add(string.Join("\n", lines));
        }
    }

    private void Quote(JsonObject obj, int depth, List<string> output)
    {
        var inner = new List<string>();
        if (String(obj["name"]) is { } name)
        {
            AddParagraph(inner, $"**{Inline(name).Trim()}**");
        }

        Blocks(obj["entries"] ?? obj["entry"], depth + 1, inner);
        if (String(obj["by"]) is { } by)
        {
            AddParagraph(inner, "— " + Inline(by));
        }

        if (inner.Count > 0)
        {
            output.Add(Prefix(string.Join("\n\n", inner), "> ", "> "));
        }
    }

    private void Table(JsonObject table, List<string> output)
    {
        var rows = new List<List<string>>();
        foreach (var row in table["rows"] as JsonArray ?? [])
        {
            var cells = row switch
            {
                JsonArray array => array,
                JsonObject obj => obj["row"] as JsonArray ?? [],
                _ => [],
            };
            rows.Add([.. cells.Select(Cell)]);
        }

        var labels = (table["colLabels"] as JsonArray ?? []).Select(Cell).ToList();
        var columns = Math.Max(labels.Count, rows.Count == 0 ? 0 : rows.Max(row => row.Count));
        if (columns == 0)
        {
            return;
        }

        if (String(table["caption"]) is { } caption)
        {
            AddParagraph(output, $"**{Inline(caption).Trim()}**");
        }

        var builder = new StringBuilder();
        AppendRow(builder, labels, columns);
        builder.Append('|').Append(string.Concat(Enumerable.Repeat(" --- |", columns))).Append('\n');
        foreach (var row in rows)
        {
            AppendRow(builder, row, columns);
        }

        output.Add(builder.ToString().TrimEnd('\n'));
    }

    private static void AppendRow(StringBuilder builder, List<string> cells, int columns)
    {
        builder.Append('|');
        for (var i = 0; i < columns; i++)
        {
            var cell = i < cells.Count ? cells[i] : string.Empty;
            builder.Append(' ').Append(cell).Append(cell.Length > 0 ? " |" : "|");
        }

        builder.Append('\n');
    }

    private string Cell(JsonNode? node)
    {
        if (node is JsonObject obj && String(obj["type"]) == "cell")
        {
            if (obj["roll"] is JsonObject roll)
            {
                return (Scalar(roll["exact"]), Scalar(roll["min"]), Scalar(roll["max"])) switch
                {
                    ({ } exact, _, _) => exact,
                    (_, { } min, { } max) => $"{min}–{max}",
                    _ => string.Empty,
                };
            }

            node = obj["entry"];
        }

        if (node is JsonValue value)
        {
            return Scalar(value) is { } text ? Inline(text).Trim() : string.Empty;
        }

        // A block inside a cell is flattened: GFM table cells hold a single line.
        var blocks = new List<string>();
        Blocks(node, 0, blocks);
        return LineBreak().Replace(string.Join(" ", blocks), " ").Trim();
    }

    private void Spellcasting(JsonObject spellcasting, int depth, List<string> output)
    {
        RunIn(output, String(spellcasting["name"]), spellcasting["headerEntries"], depth);

        var lines = new List<string>();
        if (spellcasting["will"] is JsonArray will)
        {
            lines.Add($"{_labels.AtWill}: {SpellList(will)}");
        }

        if (spellcasting["daily"] is JsonObject daily)
        {
            var uses = daily
                .Select(pair => (pair.Key, Count: int.TryParse(pair.Key.TrimEnd('e'), CultureInfo.InvariantCulture, out var count) ? count : 0))
                .OrderByDescending(pair => pair.Count)
                .ThenBy(pair => pair.Key, StringComparer.Ordinal);
            foreach (var (key, _) in uses)
            {
                if (daily[key] is JsonArray spells)
                {
                    lines.Add($"{_labels.PerDay(key.TrimEnd('e'), key.EndsWith('e'))}: {SpellList(spells)}");
                }
            }
        }

        if (spellcasting["spells"] is JsonObject levels)
        {
            var ordered = levels
                .Select(pair => (pair.Value, Level: int.TryParse(pair.Key, CultureInfo.InvariantCulture, out var level) ? level : -1))
                .Where(pair => pair.Level >= 0)
                .OrderBy(pair => pair.Level);
            foreach (var (value, level) in ordered)
            {
                if (value is JsonObject entry && entry["spells"] is JsonArray spells)
                {
                    var label = level == 0 ? _labels.Cantrips : _labels.SpellLevel(level, Int(entry["slots"]));
                    lines.Add($"{label}: {SpellList(spells)}");
                }
            }
        }

        if (lines.Count > 0)
        {
            output.Add(string.Join("\n", lines.Select(line => "- " + line)));
        }

        Blocks(spellcasting["footerEntries"], depth, output);
    }

    private string SpellList(JsonArray spells) =>
        string.Join(", ", spells.Select(InlineNode).Where(text => text.Length > 0));

    private string InlineNode(JsonNode? node) => node switch
    {
        JsonValue value when Scalar(value) is { } text => Inline(text).Trim(),
        JsonObject obj when obj["entry"] is JsonValue entry && Scalar(entry) is { } text => Inline(text).Trim(),
        _ => string.Empty,
    };

    private static string AbilityList(JsonObject obj) =>
        JoinOr((obj["attributes"] as JsonArray ?? [])
            .Select(String)
            .OfType<string>()
            .Select(ability => Abilities.GetValueOrDefault(ability, ability)));

    private static void AddParagraph(List<string> output, string markdown)
    {
        var text = markdown.Trim();
        if (text.Length > 0)
        {
            output.Add(EscapeLineStart(text));
        }
    }

    // Plain text at the start of a line could otherwise open a heading, quote, list or setext underline.
    private static string EscapeLineStart(string text) =>
        LineStart().Replace(text, @"${digits}\${mark}", 1);

    private static string Prefix(string text, string first, string rest)
    {
        var lines = text.Split('\n');
        var builder = new StringBuilder();
        for (var i = 0; i < lines.Length; i++)
        {
            var prefix = i == 0 ? first : rest;
            builder.Append(lines[i].Length == 0 ? prefix.TrimEnd() : prefix + lines[i]);
            if (i < lines.Length - 1)
            {
                builder.Append('\n');
            }
        }

        return builder.ToString();
    }

    private static string? Scalar(JsonNode? node) => node is JsonValue value
        ? value.TryGetValue<string>(out var text) ? text
        : value.TryGetValue<System.Text.Json.JsonElement>(out var element) && element.ValueKind == System.Text.Json.JsonValueKind.Number ? element.GetRawText()
        : value.TryGetValue<int>(out var number) ? number.ToString(CultureInfo.InvariantCulture)
        : null
        : null;

    [GeneratedRegex(@"^(?:(?<digits>\d{1,9})(?<mark>[.)])(?=\s|$)|(?<mark>[#>+=-]))")]
    private static partial Regex LineStart();
}
