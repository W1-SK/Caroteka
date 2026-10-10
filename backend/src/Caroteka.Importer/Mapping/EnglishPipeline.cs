using System.Text.Json.Nodes;
using Caroteka.Domain;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.FiveETools;
using Caroteka.Importer.Reporting;

namespace Caroteka.Importer.Mapping;

// load -> resolve _copy -> expand _versions -> 2014 filter -> scope filter -> domain rows.
internal sealed class EnglishPipeline(FiveEToolsData data, ImportScope scope, ImportReport report)
{
    public const string RevisedEdition = "2024 edition source";
    public const string NotSrd = "not part of SRD 5.1";

    // Metadata about artwork, sound and other books is not SRD content and is left out of SRD imports.
    private static readonly string[] SrdExcludedProperties =
    [
        "hasFluff", "hasFluffImages", "fluff", "soundClip", "altArt", "hasToken", "token", "tokenUrl",
        "foundryTokenScale", "reprintedAs", "otherSources", "referenceSources", "cover", "contents",
    ];

    private readonly CopyResolver _resolver = new(data.Pools);
    private readonly EditionPolicy _edition = new(data.Books, data.Adventures);

    public EditionPolicy Edition => _edition;

    public List<EnglishEntry> Build(CompendiumCategory category)
    {
        var candidates = new List<(ResolvedRecord Record, string Kind)>();
        foreach (var raw in data.Records[category])
        {
            try
            {
                var resolved = _resolver.Resolve(raw.Kind, raw.Data);
                candidates.Add((resolved, raw.Kind));
                candidates.AddRange(VersionExpander.Expand(resolved, raw.Kind).Select(version => (version, raw.Kind)));
            }
            catch (ImportException exception)
            {
                report.Fail(category, exception.Message);
            }
        }

        var entries = new List<EnglishEntry>();
        foreach (var (record, kind) in candidates)
        {
            var reference = RecordRef.Of(record.Data, kind);
            try
            {
                if (_edition.IsRevised(record))
                {
                    report.Skip(category, RevisedEdition, reference.ToString());
                    continue;
                }

                var srdName = record.Data["srd"] switch
                {
                    JsonValue value when value.TryGetValue<string>(out var alias) && !string.IsNullOrWhiteSpace(alias) => alias,
                    _ => null,
                };
                var isSrd = srdName is not null || record.Data["srd"] is JsonValue flag && flag.TryGetValue<bool>(out var srd) && srd;
                if (scope == ImportScope.Srd && !isSrd)
                {
                    report.Skip(category, NotSrd, reference.ToString());
                    continue;
                }

                var name = srdName ?? reference.Name;
                var header = new CompendiumEntryHeader(
                    $"{CompendiumKey.Slugify(name)}|{CompendiumKey.Slugify(reference.Source)}",
                    CompendiumLanguage.English,
                    name,
                    scope == ImportScope.Full && srdName is not null ? reference.Name : null,
                    reference.Source,
                    FiveEText.Int(record.Data["page"]) is { } page and > 0 ? page : null,
                    isSrd ? ContentOrigin.Srd : ContentOrigin.Full,
                    isSrd,
                    OwnerUserId: null,
                    BuildDataJson(record.Data, name));

                var outcome = Map(category, kind, record.Data, header, reference.Name);
                if (outcome.Row is null)
                {
                    report.Skip(category, outcome.SkipReason!, reference.ToString());
                    continue;
                }

                entries.Add(new EnglishEntry(outcome.Row, kind, reference.Name, srdName, record.VersionOf is not null));
            }
            catch (Exception exception) when (exception is ImportException or DomainException)
            {
                report.Fail(category, $"{kind} '{reference}': {exception.Message}");
            }
        }

        var assigned = AssignKeys(category, entries);
        report[category].BuiltEnglish = assigned.Count;
        return assigned;
    }

    // Base records claim their keys first; a version whose name slug is already taken gets a
    // "-variant" suffix. Load order is deterministic (sorted files), so the result is stable across runs.
    private List<EnglishEntry> AssignKeys(CompendiumCategory category, List<EnglishEntry> entries)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<EnglishEntry>(entries.Count);

        foreach (var entry in entries.Where(entry => !entry.IsVersion))
        {
            if (!taken.Add(entry.Row.Header.Key))
            {
                report.Fail(category, $"duplicate key '{entry.Row.Header.Key}' ({entry.Kind} '{entry.FiveEToolsName}').");
                continue;
            }

            result.Add(entry);
        }

        foreach (var entry in entries.Where(entry => entry.IsVersion))
        {
            var key = entry.Row.Header.Key;
            if (taken.Add(key))
            {
                result.Add(entry);
                continue;
            }

            var separator = key.IndexOf('|', StringComparison.Ordinal);
            var alternative = $"{key[..separator]}-variant{key[separator..]}";
            if (!taken.Add(alternative))
            {
                report.Fail(category, $"version key '{key}' collides and '{alternative}' is taken as well.");
                continue;
            }

            result.Add(entry with { Row = entry.Row.WithHeader(entry.Row.Header with { Key = alternative }) });
        }

        return result;
    }

    private MapOutcome Map(CompendiumCategory category, string kind, JsonObject record, CompendiumEntryHeader header, string originalName) =>
        category switch
        {
            CompendiumCategory.Spell => SpellMapping.Map(record, header, originalName, data.SpellSourceLookup, _edition),
            CompendiumCategory.Monster => MonsterMapping.Map(record, header),
            CompendiumCategory.Item => ItemMapping.Map(record, header),
            CompendiumCategory.Class => CharacterOptionMapping.Class(record, header),
            CompendiumCategory.Race => CharacterOptionMapping.Race(record, header),
            CompendiumCategory.Background => CharacterOptionMapping.Background(record, header),
            CompendiumCategory.Feat => CharacterOptionMapping.Feat(record, header),
            CompendiumCategory.Condition => ReferenceMapping.Condition(kind, header),
            CompendiumCategory.Book => ReferenceMapping.Book(record, header),
            CompendiumCategory.Adventure => ReferenceMapping.Adventure(record, header),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };

    private string BuildDataJson(JsonObject record, string name)
    {
        var copy = (JsonObject)record.DeepClone();
        copy.Remove("_versions");
        if (scope == ImportScope.Srd)
        {
            foreach (var property in SrdExcludedProperties)
            {
                copy.Remove(property);
            }

            copy["name"] = name;
        }

        return DataJson.Serialize(copy);
    }
}
