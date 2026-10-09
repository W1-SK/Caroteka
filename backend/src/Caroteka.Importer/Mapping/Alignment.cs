using System.Text.Json.Nodes;
using static Caroteka.Importer.Mapping.FiveEText;

namespace Caroteka.Importer.Mapping;

// Renders 5e.tools alignment codes: L/N/C (law axis), G/N/E (moral axis), NX/NY (neutral on one
// axis), U (unaligned), A (any). Sets of codes describe ranges such as "any evil alignment".
internal static class Alignment
{
    private static readonly Dictionary<string, string> Words = new(StringComparer.Ordinal)
    {
        ["L"] = "lawful", ["N"] = "neutral", ["NX"] = "neutral", ["NY"] = "neutral", ["C"] = "chaotic",
        ["G"] = "good", ["E"] = "evil", ["U"] = "unaligned", ["A"] = "any alignment",
    };

    private static readonly (string[] Codes, string Text)[] Ranges =
    [
        (["L", "NX", "C", "G", "NY", "E"], "any alignment"),
        (["NX", "C", "G", "NY", "E"], "any non-lawful alignment"),
        (["L", "NX", "C", "NY", "E"], "any non-good alignment"),
        (["L", "NX", "C", "G", "NY"], "any non-evil alignment"),
        (["L", "NX", "G", "NY", "E"], "any non-chaotic alignment"),
        (["L", "NX", "C", "E"], "any evil alignment"),
        (["L", "NX", "C", "G"], "any good alignment"),
        (["L", "G", "NY", "E"], "any lawful alignment"),
        (["C", "G", "NY", "E"], "any chaotic alignment"),
        (["NX", "NY", "N"], "neutral"),
    ];

    public static string Render(JsonNode? node)
    {
        var text = node switch
        {
            JsonArray array when array.All(item => item is JsonValue) => Codes(Strings(array).ToList()),
            JsonArray array => JoinOr(array.Select(Alternative).OfType<string>()),
            _ => null,
        };

        return string.IsNullOrWhiteSpace(text) ? "unaligned" : text;
    }

    private static string? Alternative(JsonNode? node) => node switch
    {
        JsonObject obj when String(obj["special"]) is { } special => Plain(special),
        JsonObject obj when obj["alignment"] is JsonArray codes =>
            Codes(Strings(codes).ToList()) + (Int(obj["chance"]) is { } chance ? $" ({chance}%)" : string.Empty),
        JsonValue value => Codes([.. Strings(new JsonArray(value.DeepClone()))]),
        _ => null,
    };

    private static string Codes(List<string> codes)
    {
        if (codes.Count == 0)
        {
            return "unaligned";
        }

        foreach (var (rangeCodes, rangeText) in Ranges)
        {
            if (rangeCodes.Length == codes.Count && rangeCodes.All(codes.Contains))
            {
                return rangeText;
            }
        }

        if (codes.Count == 1)
        {
            return Words.GetValueOrDefault(codes[0], codes[0].ToLowerInvariant());
        }

        if (codes.Count == 2 && codes[0] is "L" or "C" or "N" or "NX" && codes[1] is "G" or "E" or "N" or "NY")
        {
            return $"{Words[codes[0]]} {Words[codes[1]]}";
        }

        return JoinOr(codes.Select(code => Words.GetValueOrDefault(code, code.ToLowerInvariant())));
    }
}
