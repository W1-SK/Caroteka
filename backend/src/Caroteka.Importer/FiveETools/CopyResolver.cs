using System.Text.Json.Nodes;

namespace Caroteka.Importer.FiveETools;

// Resolves the 5e.tools "_copy" format: a record names a base record (same kind), inherits its
// properties, overrides them with its own and then applies templates and a "_mod" block. Chains are
// resolved recursively; a cycle or a missing base fails the import.
internal sealed class CopyResolver(IReadOnlyDictionary<string, RecordPool> pools)
{
    public const string TemplateKind = "monsterTemplate";

    // Metadata describing the base record itself (licence flags, page, artwork, versions) is not
    // inherited unless the copy lists it in "_preserve". Inheriting "srd" would mark a derived,
    // non-SRD creature as SRD content.
    private static readonly HashSet<string> NotInherited = new(StringComparer.Ordinal)
    {
        "page", "otherSources", "srd", "srd52", "basicRules", "basicRules2024", "reprintedAs",
        "hasFluff", "hasFluffImages", "hasToken", "_versions",
        "legendaryGroup", "environment", "soundClip", "altArt", "variant", "dragonCastingColor", "familiar",
        "lootTables", "tier",
    };

    private readonly Dictionary<string, ResolvedRecord> _cache = new(StringComparer.Ordinal);

    public ResolvedRecord Resolve(string kind, JsonObject raw)
    {
        var resolved = Resolve(kind, raw, new HashSet<string>(StringComparer.Ordinal));
        return resolved with { Data = (JsonObject)resolved.Data.DeepClone() };
    }

    private ResolvedRecord Resolve(string kind, JsonObject raw, HashSet<string> visiting)
    {
        var self = RecordRef.Of(raw, kind);
        if (raw["_copy"] is not JsonObject copy)
        {
            return new ResolvedRecord(raw, new HashSet<string>([self.Source], StringComparer.OrdinalIgnoreCase));
        }

        var cacheKey = $"{kind}:{self.Lookup}";
        if (_cache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var context = $"{kind} '{self}'";
        if (!visiting.Add(cacheKey))
        {
            throw new ImportException($"{context}: _copy cycle detected.");
        }

        var pool = Pool(kind, context);
        var baseRef = new RecordRef(
            copy["name"]?.GetValue<string>() ?? throw new ImportException($"{context}: _copy without name."),
            copy["source"]?.GetValue<string>() ?? throw new ImportException($"{context}: _copy without source."));
        var resolvedBase = Resolve(kind, pool.Find(baseRef, context), visiting);

        var preserve = (copy["_preserve"] as JsonObject)?.Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal) ?? [];
        var result = new JsonObject();
        foreach (var (property, value) in resolvedBase.Data)
        {
            if (!NotInherited.Contains(property) || preserve.Contains(property) || preserve.Contains("*"))
            {
                result[property] = value?.DeepClone();
            }
        }

        foreach (var (property, value) in raw)
        {
            if (property != "_copy")
            {
                result[property] = value?.DeepClone();
            }
        }

        var sources = new HashSet<string>(resolvedBase.ChainSources, StringComparer.OrdinalIgnoreCase) { self.Source };

        if (copy["_templates"] is JsonArray templates)
        {
            var templatePool = Pool(TemplateKind, context);
            foreach (var template in templates.OfType<JsonObject>())
            {
                var templateRef = RecordRef.Of(template, $"{context} template");
                var resolvedTemplate = Resolve(TemplateKind, templatePool.Find(templateRef, context), visiting);
                ApplyTemplate(result, resolvedTemplate.Data, $"{context} template '{templateRef}'");
                sources.UnionWith(resolvedTemplate.ChainSources);
            }
        }

        if (copy["_mod"] is JsonObject mods)
        {
            ModApplier.Apply(result, mods, context);
        }

        visiting.Remove(cacheKey);
        var resolved = new ResolvedRecord(result, sources);
        _cache[cacheKey] = resolved;
        return resolved;
    }

    private static void ApplyTemplate(JsonObject target, JsonObject template, string context)
    {
        if (template["apply"] is not JsonObject apply)
        {
            throw new ImportException($"{context}: template without 'apply'.");
        }

        if (apply["_root"] is JsonObject root)
        {
            foreach (var (property, value) in root)
            {
                target[property] = value?.DeepClone();
            }
        }

        if (apply["_mod"] is JsonObject mods)
        {
            ModApplier.Apply(target, mods, context);
        }
    }

    private RecordPool Pool(string kind, string context) =>
        pools.TryGetValue(kind, out var pool)
            ? pool
            : throw new ImportException($"{context}: no records of kind '{kind}' are loaded.");
}
