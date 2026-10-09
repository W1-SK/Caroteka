using System.Text.Json;
using System.Text.Json.Nodes;

namespace Caroteka.Importer.FiveETools;

// Expands "_versions" into standalone records. A version is either a plain object (overriding
// properties plus an optional "_mod") or an "_abstract" template with "_implementations" that fill in
// its {{variables}}.
internal static class VersionExpander
{
    // A version is new content derived from the base, so the base's licence flags, artwork and
    // versions never carry over.
    private static readonly string[] Dropped =
    [
        "_versions", "srd", "srd52", "basicRules", "basicRules2024", "reprintedAs",
        "hasToken", "hasFluff", "hasFluffImages", "soundClip", "altArt",
    ];

    public static IEnumerable<ResolvedRecord> Expand(ResolvedRecord baseRecord, string kind)
    {
        if (baseRecord.Data["_versions"] is not JsonArray versions)
        {
            yield break;
        }

        var baseRef = RecordRef.Of(baseRecord.Data, kind);
        var context = $"{kind} '{baseRef}' _versions";

        foreach (var version in versions)
        {
            if (version is not JsonObject versionObject)
            {
                throw new ImportException($"{context}: version is not an object.");
            }

            if (versionObject["_abstract"] is JsonObject template)
            {
                var implementations = versionObject["_implementations"] as JsonArray
                    ?? throw new ImportException($"{context}: _abstract without _implementations.");
                foreach (var implementation in implementations.OfType<JsonObject>())
                {
                    yield return Build(baseRecord, baseRef, Implement(template, implementation, context), context);
                }
            }
            else
            {
                yield return Build(baseRecord, baseRef, versionObject, context);
            }
        }
    }

    private static JsonObject Implement(JsonObject template, JsonObject implementation, string context)
    {
        var json = template.ToJsonString();
        if (implementation["_variables"] is JsonObject variables)
        {
            foreach (var (name, value) in variables)
            {
                if (value is JsonValue scalar && scalar.TryGetValue<string>(out var text))
                {
                    // Encode as JSON string content so a quote or backslash in the value cannot break the document.
                    var encoded = JsonSerializer.Serialize(text)[1..^1];
                    json = json.Replace("{{" + name + "}}", encoded, StringComparison.Ordinal);
                }
                else if (value is not null)
                {
                    // Structured variables can only stand for a whole value.
                    json = json.Replace("\"{{" + name + "}}\"", value.ToJsonString(), StringComparison.Ordinal);
                }
            }
        }

        if (json.Contains("{{", StringComparison.Ordinal))
        {
            throw new ImportException($"{context}: unresolved variable in {json[..Math.Min(json.Length, 120)]}.");
        }

        var merged = (JsonObject)JsonNode.Parse(json)!;
        foreach (var (property, value) in implementation)
        {
            if (property != "_variables")
            {
                merged[property] = value?.DeepClone();
            }
        }

        return merged;
    }

    private static ResolvedRecord Build(ResolvedRecord baseRecord, RecordRef baseRef, JsonObject version, string context)
    {
        var result = (JsonObject)baseRecord.Data.DeepClone();
        foreach (var property in Dropped)
        {
            result.Remove(property);
        }

        // A null in a version unsets the inherited property (a severed limb has no senses or skills).
        foreach (var (property, value) in version)
        {
            if (property == "_mod")
            {
                continue;
            }

            if (value is null)
            {
                result.Remove(property);
            }
            else
            {
                result[property] = value.DeepClone();
            }
        }

        var versionRef = RecordRef.Of(result, context);
        if (version["_mod"] is JsonObject mods)
        {
            ModApplier.Apply(result, mods, $"{context} '{versionRef.Name}'");
        }

        result["_versionOf"] = new JsonObject { ["name"] = baseRef.Name, ["source"] = baseRef.Source };

        var sources = new HashSet<string>(baseRecord.ChainSources, StringComparer.OrdinalIgnoreCase) { versionRef.Source };
        return new ResolvedRecord(result, sources, baseRef);
    }
}
