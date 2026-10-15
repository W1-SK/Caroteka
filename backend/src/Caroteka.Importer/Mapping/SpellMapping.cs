using System.Text.Json.Nodes;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.FiveETools;
using static Caroteka.Importer.Mapping.FiveEText;

namespace Caroteka.Importer.Mapping;

internal static class SpellMapping
{
    private static readonly Dictionary<string, string> Schools = new(StringComparer.Ordinal)
    {
        ["A"] = "Abjuration", ["C"] = "Conjuration", ["D"] = "Divination", ["E"] = "Enchantment",
        ["V"] = "Evocation", ["I"] = "Illusion", ["N"] = "Necromancy", ["T"] = "Transmutation", ["P"] = "Psionic",
    };

    public static string ClassKey(string name, string source) => $"{name.ToLowerInvariant()}|{source.ToLowerInvariant()}";

    // srdClasses restricts the class lists to SRD classes (SRD scope); null keeps every 2014 class.
    public static MapOutcome Map(
        JsonObject data,
        CompendiumEntryHeader header,
        string originalName,
        JsonObject lookup,
        EditionPolicy edition,
        IReadOnlySet<string>? srdClasses = null)
    {
        var context = $"spell '{originalName}|{header.Source}'";
        var schoolCode = String(data["school"]) ?? throw new ImportException($"{context}: missing school.");
        var school = Schools.TryGetValue(schoolCode, out var name) ? name : throw new ImportException($"{context}: unknown school '{schoolCode}'.");
        var duration = data["duration"] as JsonArray ?? [];
        var classes = Classes(data, header.Source, originalName, lookup, edition, srdClasses);
        var damageTypes = Strings(data["damageInflict"]).ToList();
        var savingThrows = Strings(data["savingThrow"]).ToList();

        return MapOutcome.Of(new SpellRow(
            header,
            Int(data["level"]) ?? throw new ImportException($"{context}: missing level."),
            school,
            school.ToLowerInvariant(),
            CastingTime(data["time"] as JsonArray ?? []),
            Range(data["range"] as JsonObject),
            Components(data["components"] as JsonObject),
            Duration(duration),
            (data["meta"] as JsonObject)?["ritual"]?.GetValue<bool>() == true,
            duration.OfType<JsonObject>().Any(d => d["concentration"]?.GetValue<bool>() == true),
            classes,
            classes.Count == 0 ? null : string.Join(", ", classes.Select(Title)),
            damageTypes,
            damageTypes.Count == 0 ? null : string.Join(", ", damageTypes.Select(Capitalize)),
            savingThrows,
            savingThrows.Count == 0 ? null : string.Join(", ", savingThrows.Select(Capitalize))));
    }

    // Class spell lists live in a generated lookup keyed by spell source and name. Lists that only
    // exist in 2024 books (or whose class is a 2024 class) are not part of the 2014 compendium.
    private static List<string> Classes(
        JsonObject data, string source, string name, JsonObject lookup, EditionPolicy edition, IReadOnlySet<string>? srdClasses)
    {
        // classVariant lists come from later books (optional class features), never from the SRD.
        string[] groups = srdClasses is null ? ["class", "classVariant"] : ["class"];
        var classes = new SortedSet<string>(StringComparer.Ordinal);
        if (lookup[source.ToLowerInvariant()]?[name.ToLowerInvariant()] is JsonObject entry)
        {
            foreach (var group in groups)
            {
                if (entry[group] is not JsonObject bySource)
                {
                    continue;
                }

                foreach (var (classSource, byClass) in bySource)
                {
                    if (edition.IsRevisedSource(classSource) || byClass is not JsonObject classList)
                    {
                        continue;
                    }

                    foreach (var (className, detail) in classList)
                    {
                        if (srdClasses is not null && !srdClasses.Contains(ClassKey(className, classSource)))
                        {
                            continue;
                        }

                        var definedIn = Strings((detail as JsonObject)?["definedInSources"]).ToList();
                        if (definedIn.Count == 0 || definedIn.Any(s => !edition.IsRevisedSource(s)))
                        {
                            classes.Add(className.ToLowerInvariant());
                        }
                    }
                }
            }
        }

        foreach (var reference in ((data["classes"] as JsonObject)?["fromClassList"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var classSource = String(reference["source"]);
            if (String(reference["name"]) is { } className
                && (classSource is null || !edition.IsRevisedSource(classSource))
                && (srdClasses is null || srdClasses.Contains(ClassKey(className, classSource ?? "phb"))))
            {
                classes.Add(className.ToLowerInvariant());
            }
        }

        return [.. classes];
    }

    private static string CastingTime(JsonArray times)
    {
        var parts = times.OfType<JsonObject>().Select(time =>
        {
            var number = Int(time["number"]) ?? 1;
            var unit = String(time["unit"]) ?? "action";
            var label = unit switch
            {
                "bonus" => "bonus action",
                _ => unit,
            };
            var text = $"{number} {label}{(number == 1 ? string.Empty : "s")}";
            return String(time["condition"]) is { } condition ? $"{text}, {Plain(condition)}" : text;
        }).ToList();

        return parts.Count == 0 ? "Special" : JoinOr(parts);
    }

    private static string Range(JsonObject? range)
    {
        if (range is null)
        {
            return "Special";
        }

        var type = String(range["type"]);
        var distance = range["distance"] as JsonObject;
        var distanceType = String(distance?["type"]);
        var amount = Int(distance?["amount"]);

        string Distance() => distanceType switch
        {
            "self" => "Self",
            "touch" => "Touch",
            "sight" => "Sight",
            "unlimited" => "Unlimited",
            "feet" => $"{amount} {(amount == 1 ? "foot" : "feet")}",
            "miles" => $"{amount} {(amount == 1 ? "mile" : "miles")}",
            _ => "Special",
        };

        return type switch
        {
            "point" => Distance(),
            "special" => "Special",
            "radius" or "line" or "cone" or "cube" or "sphere" or "hemisphere" or "cylinder" or "emanation" =>
                $"Self ({amount}-{(distanceType == "miles" ? "mile" : "foot")} {type})",
            _ => Distance(),
        };
    }

    private static string Components(JsonObject? components)
    {
        if (components is null)
        {
            return "None";
        }

        var parts = new List<string>();
        if (components["v"]?.GetValue<bool>() == true)
        {
            parts.Add("V");
        }

        if (components["s"]?.GetValue<bool>() == true)
        {
            parts.Add("S");
        }

        switch (components["m"])
        {
            case JsonValue value when value.TryGetValue<string>(out var text):
                parts.Add($"M ({Plain(text)})");
                break;
            case JsonObject material when String(material["text"]) is { } text:
                parts.Add($"M ({Plain(text)})");
                break;
            case JsonValue value when value.TryGetValue<bool>(out var hasMaterial) && hasMaterial:
                parts.Add("M");
                break;
        }

        return parts.Count == 0 ? "None" : string.Join(", ", parts);
    }

    private static string Duration(JsonArray durations)
    {
        var parts = durations.OfType<JsonObject>().Select(duration =>
        {
            switch (String(duration["type"]))
            {
                case "instant":
                    return "Instantaneous";
                case "permanent":
                    var ends = Strings(duration["ends"]).ToList();
                    return ends.Contains("dispel")
                        ? ends.Contains("trigger") ? "Until dispelled or triggered" : "Until dispelled"
                        : "Permanent";
                case "timed":
                    var inner = duration["duration"] as JsonObject;
                    var amount = Int(inner?["amount"]) ?? 1;
                    var unit = String(inner?["type"]) ?? "round";
                    var span = $"{amount} {unit}{(amount == 1 ? string.Empty : "s")}";
                    return duration["concentration"]?.GetValue<bool>() == true
                        ? $"Concentration, up to {span}"
                        : inner?["upTo"]?.GetValue<bool>() == true ? $"Up to {span}" : span;
                default:
                    return "Special";
            }
        }).ToList();

        return parts.Count == 0 ? "Special" : JoinOr(parts);
    }
}
