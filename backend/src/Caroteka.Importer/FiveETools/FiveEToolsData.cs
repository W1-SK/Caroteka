using System.Text.Json.Nodes;
using Caroteka.Domain.Compendium;

namespace Caroteka.Importer.FiveETools;

internal sealed record RawRecord(string Kind, JsonObject Data);

// Loads the 5e.tools data directory layout. Every file the import depends on is required, so a
// wrong path fails up front instead of silently importing an empty collection.
internal sealed class FiveEToolsData
{
    private FiveEToolsData(
        Dictionary<string, RecordPool> pools,
        Dictionary<CompendiumCategory, List<RawRecord>> records,
        JsonObject spellSourceLookup,
        JsonArray books,
        JsonArray adventures)
    {
        Pools = pools;
        Records = records;
        SpellSourceLookup = spellSourceLookup;
        Books = books;
        Adventures = adventures;
    }

    public IReadOnlyDictionary<string, RecordPool> Pools { get; }

    public IReadOnlyDictionary<CompendiumCategory, List<RawRecord>> Records { get; }

    public JsonObject SpellSourceLookup { get; }

    public JsonArray Books { get; }

    public JsonArray Adventures { get; }

    public static FiveEToolsData Load(string root)
    {
        if (!Directory.Exists(root))
        {
            throw new ImportException($"5e.tools data directory '{root}' does not exist.");
        }

        var pools = new Dictionary<string, RecordPool>(StringComparer.Ordinal);
        var records = Enum.GetValues<CompendiumCategory>().ToDictionary(category => category, _ => new List<RawRecord>());

        void Read(CompendiumCategory? category, string file, params string[] kinds)
        {
            var document = ReadObject(Path.Combine(root, file));
            foreach (var kind in kinds)
            {
                if (document[kind] is not JsonArray array)
                {
                    continue;
                }

                var poolKind = kind == "baseitem" ? "item" : kind;
                if (!pools.TryGetValue(poolKind, out var pool))
                {
                    pools[poolKind] = pool = new RecordPool(poolKind);
                }

                foreach (var record in array.OfType<JsonObject>())
                {
                    pool.Add(record);
                    if (category is not null)
                    {
                        records[category.Value].Add(new RawRecord(kind, record));
                    }
                }
            }
        }

        foreach (var file in Files(root, "spells", "spells-*.json"))
        {
            Read(CompendiumCategory.Spell, file, "spell");
        }

        foreach (var file in Files(root, "bestiary", "bestiary-*.json"))
        {
            Read(CompendiumCategory.Monster, file, "monster");
        }

        Read(null, Path.Combine("bestiary", "template.json"), CopyResolver.TemplateKind);

        foreach (var file in Files(root, "class", "class-*.json"))
        {
            Read(CompendiumCategory.Class, file, "class");
        }

        Read(CompendiumCategory.Item, "items.json", "item");
        Read(CompendiumCategory.Item, "items-base.json", "baseitem");
        Read(CompendiumCategory.Race, "races.json", "race");
        Read(CompendiumCategory.Background, "backgrounds.json", "background");
        Read(CompendiumCategory.Feat, "feats.json", "feat");
        Read(CompendiumCategory.Condition, "conditionsdiseases.json", "condition", "disease", "status");
        Read(CompendiumCategory.Book, "books.json", "book");
        Read(CompendiumCategory.Adventure, "adventures.json", "adventure");

        var lookup = ReadObject(Path.Combine(root, "generated", "gendata-spell-source-lookup.json"));
        var books = ReadObject(Path.Combine(root, "books.json"))["book"] as JsonArray ?? [];
        var adventures = ReadObject(Path.Combine(root, "adventures.json"))["adventure"] as JsonArray ?? [];

        return new FiveEToolsData(pools, records, lookup, books, adventures);
    }

    private static IEnumerable<string> Files(string root, string directory, string pattern)
    {
        var path = Path.Combine(root, directory);
        if (!Directory.Exists(path))
        {
            throw new ImportException($"Required directory '{path}' does not exist.");
        }

        var files = Directory.GetFiles(path, pattern).Order(StringComparer.Ordinal).ToList();
        return files.Count > 0
            ? files.Select(file => Path.GetRelativePath(root, file))
            : throw new ImportException($"No '{pattern}' files found in '{path}'.");
    }

    internal static JsonObject ReadObject(string path)
    {
        if (!File.Exists(path))
        {
            throw new ImportException($"Required file '{path}' does not exist.");
        }

        using var stream = File.OpenRead(path);
        return JsonNode.Parse(stream) as JsonObject
            ?? throw new ImportException($"'{path}' does not contain a JSON object.");
    }
}
