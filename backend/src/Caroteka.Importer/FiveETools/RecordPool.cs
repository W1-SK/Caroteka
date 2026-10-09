using System.Text.Json.Nodes;

namespace Caroteka.Importer.FiveETools;

// All raw records of one 5e.tools kind, including 2024 ones: a 2014 record may copy from them and
// must still be resolved before the edition filter can exclude it.
internal sealed class RecordPool
{
    private readonly Dictionary<string, List<JsonObject>> _records = new(StringComparer.Ordinal);

    public RecordPool(string kind) => Kind = kind;

    public string Kind { get; }

    public void Add(JsonObject record)
    {
        var lookup = RecordRef.Of(record, Kind).Lookup;
        if (!_records.TryGetValue(lookup, out var list))
        {
            _records[lookup] = list = [];
        }

        list.Add(record);
    }

    public JsonObject Find(RecordRef reference, string context)
    {
        if (!_records.TryGetValue(reference.Lookup, out var matches))
        {
            throw new ImportException($"{context}: _copy target {Kind} '{reference}' does not exist.");
        }

        return matches.Count == 1
            ? matches[0]
            : throw new ImportException($"{context}: _copy target {Kind} '{reference}' is ambiguous.");
    }
}
