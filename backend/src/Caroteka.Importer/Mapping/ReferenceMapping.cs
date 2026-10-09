using System.Globalization;
using System.Text.Json.Nodes;
using Caroteka.Domain.Compendium;
using static Caroteka.Importer.Mapping.FiveEText;

namespace Caroteka.Importer.Mapping;

internal static class ReferenceMapping
{
    public static MapOutcome Condition(string kind, CompendiumEntryHeader header) =>
        MapOutcome.Of(new ConditionRow(header, Capitalize(kind), kind));

    public static MapOutcome Book(JsonObject data, CompendiumEntryHeader header) => MapOutcome.Of(new BookRow(
        header,
        String(data["id"]) ?? header.Source,
        String(data["group"]),
        Date(data["published"]),
        String(data["author"])));

    public static MapOutcome Adventure(JsonObject data, CompendiumEntryHeader header)
    {
        var level = data["level"] as JsonObject;
        return MapOutcome.Of(new AdventureRow(
            header,
            String(data["id"]) ?? header.Source,
            String(data["storyline"]),
            Int(level?["start"]),
            Int(level?["end"]),
            Date(data["published"]),
            String(data["author"])));
    }

    public static DateOnly? Date(JsonNode? node) =>
        String(node) is { } text && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}
