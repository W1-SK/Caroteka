using System.Text.Json.Nodes;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.FiveETools;

namespace Caroteka.Importer.Czech;

internal sealed record CzechEntry(string Name, string OriginalName, string? Source, JsonObject Data);

// Czech translations keyed by both their Czech and English names, so each record appears twice in
// the files; entries are de-duplicated by (originalName, source).
internal sealed class CzechData
{
    private static readonly (CompendiumCategory Category, string File)[] Files =
    [
        (CompendiumCategory.Spell, "spells_cs.json"),
        (CompendiumCategory.Monster, "monsters_cs.json"),
        (CompendiumCategory.Item, "items_cs.json"),
        (CompendiumCategory.Condition, "conditions_cs.json"),
    ];

    private CzechData(Dictionary<CompendiumCategory, List<CzechEntry>> entries) => Entries = entries;

    public IReadOnlyDictionary<CompendiumCategory, List<CzechEntry>> Entries { get; }

    // The full data set must be complete; an SRD translation may cover only some collections.
    public static CzechData Load(string root, bool requireAll)
    {
        if (!Directory.Exists(root))
        {
            throw new ImportException($"Czech data directory '{root}' does not exist.");
        }

        var entries = Enum.GetValues<CompendiumCategory>().ToDictionary(category => category, _ => new List<CzechEntry>());
        var found = 0;

        foreach (var (category, file) in Files)
        {
            var path = Path.Combine(root, file);
            if (!File.Exists(path))
            {
                if (requireAll)
                {
                    throw new ImportException($"Required file '{path}' does not exist.");
                }

                continue;
            }

            found++;
            entries[category].AddRange(Distinct(FiveEToolsData.ReadObject(path), path));
        }

        var books = Path.Combine(root, "books.json");
        if (File.Exists(books))
        {
            found++;
            foreach (var book in (FiveEToolsData.ReadObject(books)["book"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var name = book["name"]?.GetValue<string>();
                var id = book["id"]?.GetValue<string>();
                if (name is null || id is null)
                {
                    throw new ImportException($"{books}: book without name or id.");
                }

                entries[CompendiumCategory.Book].Add(new CzechEntry(name, id, book["source"]?.GetValue<string>() ?? id, book));
            }
        }
        else if (requireAll)
        {
            throw new ImportException($"Required file '{books}' does not exist.");
        }

        return found > 0 ? new CzechData(entries) : throw new ImportException($"No Czech data files found in '{root}'.");
    }

    private static IEnumerable<CzechEntry> Distinct(JsonObject document, string path)
    {
        var seen = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var (_, value) in document)
        {
            if (value is not JsonObject entry)
            {
                throw new ImportException($"{path}: entry is not an object.");
            }

            var name = entry["name"]?.GetValue<string>();
            var originalName = entry["originalName"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(originalName))
            {
                throw new ImportException($"{path}: entry without name or originalName.");
            }

            var source = entry["source"]?.GetValue<string>();
            var identity = $"{originalName.ToLowerInvariant()}|{source?.ToLowerInvariant()}";
            if (seen.TryGetValue(identity, out var previous))
            {
                if (!JsonNode.DeepEquals(previous, entry))
                {
                    throw new ImportException($"{path}: conflicting translations for '{originalName}' ({source}).");
                }

                continue;
            }

            seen[identity] = entry;
            yield return new CzechEntry(name, originalName, source, entry);
        }
    }
}
