using System.Globalization;
using System.Text.Json.Nodes;

namespace Caroteka.Importer.FiveETools;

internal static class ChallengeRating
{
    private static readonly Dictionary<string, int> Experience = new(StringComparer.Ordinal)
    {
        ["0"] = 10, ["1/8"] = 25, ["1/4"] = 50, ["1/2"] = 100, ["1"] = 200, ["2"] = 450, ["3"] = 700,
        ["4"] = 1100, ["5"] = 1800, ["6"] = 2300, ["7"] = 2900, ["8"] = 3900, ["9"] = 5000, ["10"] = 5900,
        ["11"] = 7200, ["12"] = 8400, ["13"] = 10000, ["14"] = 11500, ["15"] = 13000, ["16"] = 15000,
        ["17"] = 18000, ["18"] = 20000, ["19"] = 22000, ["20"] = 25000, ["21"] = 33000, ["22"] = 41000,
        ["23"] = 50000, ["24"] = 62000, ["25"] = 75000, ["26"] = 90000, ["27"] = 105000, ["28"] = 120000,
        ["29"] = 135000, ["30"] = 155000,
    };

    // The rating is a string ("1/4"), an object ({"cr": "10", "lair": "11"}) or absent/null for creatures
    // whose rating scales with a spell; "Unknown" also exists. Anything without a fixed rating is null.
    public static string? Text(JsonNode? node) => node switch
    {
        JsonValue value when value.TryGetValue<string>(out var text) => text,
        JsonObject obj => obj["cr"]?.GetValue<string>(),
        _ => null,
    };

    public static decimal? Parse(JsonNode? node) => Parse(Text(node));

    public static decimal? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var slash = text.IndexOf('/', StringComparison.Ordinal);
        if (slash > 0
            && decimal.TryParse(text[..slash], NumberStyles.None, CultureInfo.InvariantCulture, out var numerator)
            && decimal.TryParse(text[(slash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var denominator)
            && denominator != 0)
        {
            return numerator / denominator;
        }

        return decimal.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var whole) ? whole : null;
    }

    public static double ExperiencePoints(string rating) =>
        Experience.TryGetValue(rating, out var xp) ? xp : 0;

    public static string Format(decimal rating) => rating switch
    {
        0.125m => "1/8",
        0.25m => "1/4",
        0.5m => "1/2",
        _ => rating.ToString("0.###", CultureInfo.InvariantCulture),
    };
}
