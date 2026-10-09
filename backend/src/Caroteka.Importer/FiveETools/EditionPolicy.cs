using System.Globalization;
using System.Text.Json.Nodes;

namespace Caroteka.Importer.FiveETools;

// The compendium follows the 2014 rules only. A source belongs to the 2024 edition when it was
// published on or after the 2024 Player's Handbook (XPHB), which every later book builds on; a
// record can also flag itself with "edition": "one".
internal sealed class EditionPolicy
{
    public static readonly DateOnly RevisedRulesRelease = new(2024, 9, 17);

    private readonly Dictionary<string, DateOnly> _published;
    private readonly SortedSet<string> _withoutMetadata = new(StringComparer.OrdinalIgnoreCase);

    public EditionPolicy(JsonArray books, JsonArray adventures)
    {
        _published = new Dictionary<string, DateOnly>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in books.Concat(adventures).OfType<JsonObject>())
        {
            var published = entry["published"]?.GetValue<string>();
            if (published is null || !DateOnly.TryParseExact(published, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                continue;
            }

            foreach (var key in new[] { entry["source"]?.GetValue<string>(), entry["id"]?.GetValue<string>() })
            {
                if (key is not null)
                {
                    _published.TryAdd(key, date);
                }
            }
        }
    }

    // Sources missing from books.json/adventures.json are small pre-2024 releases (web supplements,
    // Unearthed Arcana); they are treated as 2014 content and listed in the report for review.
    public IReadOnlyCollection<string> SourcesWithoutMetadata => _withoutMetadata;

    public DateOnly? Published(string source) => _published.TryGetValue(source, out var date) ? date : null;

    public bool IsRevisedSource(string source)
    {
        if (_published.TryGetValue(source, out var date))
        {
            return date >= RevisedRulesRelease;
        }

        _withoutMetadata.Add(source);
        return false;
    }

    public bool IsRevised(ResolvedRecord record) =>
        record.Data["edition"]?.GetValue<string>() == "one" || record.ChainSources.Any(IsRevisedSource);
}
