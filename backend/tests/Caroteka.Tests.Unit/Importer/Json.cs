using System.Text.Json.Nodes;

namespace Caroteka.Tests.Unit.Importer;

internal static class Json
{
    public static JsonObject Object(string json) => (JsonObject)JsonNode.Parse(json)!;

    public static string[] Names(JsonNode? array) =>
        ((JsonArray)array!).Select(node => node is JsonObject obj ? obj["name"]!.GetValue<string>() : node!.GetValue<string>()).ToArray();

    public static string FixturePath(params string[] parts) =>
        Path.Combine([AppContext.BaseDirectory, "Fixtures", .. parts]);
}
