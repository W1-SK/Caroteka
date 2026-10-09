using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Caroteka.Importer.FiveETools;

namespace Caroteka.Importer.Mapping;

internal static class FiveEText
{
    public static readonly IReadOnlyDictionary<string, string> Abilities = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["str"] = "Strength", ["dex"] = "Dexterity", ["con"] = "Constitution",
        ["int"] = "Intelligence", ["wis"] = "Wisdom", ["cha"] = "Charisma",
    };

    public static string Plain(string text) => TaggedText.Strip(text).Trim();

    public static string? String(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    public static int? Int(JsonNode? node) => node is JsonValue value
        ? value.TryGetValue<int>(out var number) ? number
        : value.TryGetValue<double>(out var real) && real == Math.Floor(real) ? (int)real
        : null
        : null;

    public static decimal? Decimal(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<decimal>(out var number) ? number : null;

    public static IEnumerable<string> Strings(JsonNode? node) =>
        node is JsonArray array ? array.Select(String).OfType<string>() : [];

    public static string Title(string text)
    {
        var builder = new StringBuilder(text.Length);
        var startOfWord = true;
        foreach (var character in text)
        {
            builder.Append(startOfWord ? char.ToUpperInvariant(character) : character);
            startOfWord = character is ' ' or '-' or '(' or '/';
        }

        return builder.ToString();
    }

    public static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    // Reduces a display value to the canonical token alphabet: ASCII lowercase, words separated by a
    // single space ("Unknown (Magic)" -> "unknown magic").
    public static string Token(string display)
    {
        var builder = new StringBuilder(display.Length);
        var pendingSeparator = false;
        foreach (var character in display.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (character is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '\'' or '-')
            {
                if (pendingSeparator && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(character);
                pendingSeparator = false;
            }
            else
            {
                pendingSeparator = true;
            }
        }

        return builder.ToString().Trim('\'', '-');
    }

    public static string JoinOr(IEnumerable<string> values)
    {
        var list = values.ToList();
        return list.Count <= 1 ? string.Concat(list) : $"{string.Join(", ", list[..^1])} or {list[^1]}";
    }

    public static string? JoinNonEmpty(string separator, IEnumerable<string?> values)
    {
        var joined = string.Join(separator, values.Where(value => !string.IsNullOrWhiteSpace(value)));
        return joined.Length == 0 ? null : joined;
    }

    // Strips a "|source" suffix from references such as "V|XPHB" or "battleaxe|phb".
    public static string WithoutSource(string reference)
    {
        var separator = reference.IndexOf('|', StringComparison.Ordinal);
        return separator < 0 ? reference : reference[..separator];
    }

    public static string Flatten(JsonNode? node)
    {
        var parts = new List<string>();
        Collect(node, parts);
        return string.Join(" ", parts);
    }

    private static void Collect(JsonNode? node, List<string> parts)
    {
        switch (node)
        {
            case JsonValue value when value.TryGetValue<string>(out var text):
                parts.Add(Plain(text));
                break;
            case JsonArray array:
                foreach (var child in array)
                {
                    Collect(child, parts);
                }

                break;
            case JsonObject obj:
                Collect(obj["entries"] ?? obj["entry"] ?? obj["items"], parts);
                break;
        }
    }
}
