using System.Text.Json.Nodes;

namespace Caroteka.Importer.FiveETools;

// 5e.tools references records by name and source, both case-insensitive.
internal readonly record struct RecordRef(string Name, string Source)
{
    public string Lookup => $"{Name.ToLowerInvariant()}|{Source.ToLowerInvariant()}";

    public override string ToString() => $"{Name}|{Source}";

    public static RecordRef Of(JsonObject record, string context)
    {
        var name = record["name"]?.GetValue<string>();
        var source = record["source"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(source))
        {
            throw new ImportException($"{context}: record without name or source.");
        }

        return new RecordRef(name, source);
    }
}
