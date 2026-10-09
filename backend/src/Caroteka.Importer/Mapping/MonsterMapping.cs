using System.Text.Json.Nodes;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.FiveETools;
using static Caroteka.Importer.Mapping.FiveEText;

namespace Caroteka.Importer.Mapping;

internal static class MonsterMapping
{
    public const string NoStatblock = "no statblock (ability scores missing)";

    private static readonly string[] AbilityKeys = ["str", "dex", "con", "int", "wis", "cha"];

    private static readonly Dictionary<string, string> Sizes = new(StringComparer.Ordinal)
    {
        ["T"] = "Tiny", ["S"] = "Small", ["M"] = "Medium", ["L"] = "Large", ["H"] = "Huge", ["G"] = "Gargantuan",
    };

    private static readonly string[] SpeedModes = ["walk", "burrow", "climb", "fly", "swim"];

    public static MapOutcome Map(JsonObject data, CompendiumEntryHeader header)
    {
        var context = $"monster '{data["name"]}|{header.Source}'";

        // A handful of NPCs are only described in prose; without ability scores there is no statblock to store.
        var scores = AbilityKeys.Select(key => Int(data[key])).ToList();
        if (scores.Any(score => score is null))
        {
            return MapOutcome.Skip(NoStatblock);
        }

        var sizeCodes = data["size"] is JsonArray ? Strings(data["size"]).ToList() : [String(data["size"]) ?? string.Empty];
        if (sizeCodes.Count == 0 || sizeCodes.Any(code => !Sizes.ContainsKey(code)))
        {
            throw new ImportException($"{context}: missing or unknown size.");
        }

        var size = JoinOr(sizeCodes.Select(code => Sizes[code]));
        var (type, typeToken) = Type(data["type"], context);
        var alignment = Alignment.Render(data["alignment"]);
        var rating = ChallengeRating.Parse(data["cr"]);

        return MapOutcome.Of(new MonsterRow(
            header,
            size,
            Sizes[sizeCodes[0]].ToLowerInvariant(),
            type,
            typeToken,
            alignment,
            Token(alignment),
            ArmorClass(data["ac"]),
            HitPoints(data["hp"] as JsonObject),
            HitPointsFormula(data["hp"] as JsonObject),
            Speed(data["speed"]),
            rating,
            rating is null ? null : ChallengeRating.Text(data["cr"]),
            new AbilityScores(scores[0]!.Value, scores[1]!.Value, scores[2]!.Value, scores[3]!.Value, scores[4]!.Value, scores[5]!.Value),
            Senses(data),
            JoinNonEmpty(", ", Strings(data["languages"]).Select(Plain))));
    }

    private static (string Display, string Token) Type(JsonNode? node, string context)
    {
        switch (node)
        {
            case JsonValue value when value.TryGetValue<string>(out var simple):
                return (Capitalize(simple), Token(simple));
            case JsonObject obj:
                var baseTypes = obj["type"] switch
                {
                    JsonValue value when value.TryGetValue<string>(out var text) => [text],
                    JsonObject choice => Strings(choice["choose"]).ToList(),
                    _ => throw new ImportException($"{context}: unsupported creature type."),
                };
                var token = Token(JoinOr(baseTypes));
                var display = Capitalize(JoinOr(baseTypes));
                if (String(obj["swarmSize"]) is { } swarm && Sizes.TryGetValue(swarm, out var swarmSize))
                {
                    display = $"Swarm of {swarmSize} {display}s";
                }

                var tags = (obj["tags"] as JsonArray ?? []).Select(tag => tag switch
                {
                    JsonObject tagObject => $"{String(tagObject["prefix"])} {String(tagObject["tag"])}".Trim(),
                    _ => String(tag),
                }).OfType<string>().ToList();

                return (tags.Count == 0 ? display : $"{display} ({string.Join(", ", tags)})", token);
            default:
                throw new ImportException($"{context}: missing creature type.");
        }
    }

    private static int ArmorClass(JsonNode? node)
    {
        var first = (node as JsonArray)?.FirstOrDefault();
        return first switch
        {
            JsonObject obj => Int(obj["ac"]) ?? 0,
            _ => Int(first) ?? 0,
        };
    }

    // A "special" value is free text, but often just a fixed number (severed limbs, objects).
    private static int HitPoints(JsonObject? hp) =>
        Int(hp?["average"])
        ?? (int.TryParse(String(hp?["special"]), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var fixedValue) ? fixedValue : 0);

    private static string HitPointsFormula(JsonObject? hp) =>
        String(hp?["formula"]) ?? (String(hp?["special"]) is { } special ? Plain(special) : "—");

    private static string Speed(JsonNode? node)
    {
        if (node is not JsonObject speed)
        {
            return Int(node) is { } plain ? $"{plain} ft." : "—";
        }

        var parts = new List<string>();
        foreach (var mode in SpeedModes)
        {
            var value = speed[mode];
            var (amount, condition) = value switch
            {
                JsonObject withCondition => (Int(withCondition["number"]), String(withCondition["condition"])),
                _ => (Int(value), null),
            };

            if (amount is null)
            {
                continue;
            }

            var text = mode == "walk" ? $"{amount} ft." : $"{mode} {amount} ft.";
            if (condition is not null)
            {
                text += $" {Plain(condition)}";
            }
            else if (mode == "fly" && speed["canHover"]?.GetValue<bool>() == true)
            {
                text += " (hover)";
            }

            parts.Add(text);
        }

        return parts.Count == 0 ? "—" : string.Join(", ", parts);
    }

    private static string? Senses(JsonObject data)
    {
        var senses = Strings(data["senses"]).Select(Plain).ToList();
        if (Int(data["passive"]) is { } passive)
        {
            senses.Add($"passive Perception {passive}");
        }

        return JoinNonEmpty(", ", senses);
    }
}
