using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Caroteka.Importer.Mapping;

internal static class DataJson
{
    // The document is stored as jsonb and re-encoded by the API, so HTML-safe escaping of every
    // non-ASCII character ("á" -> "á") would only make the stored text unreadable.
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Serialize(JsonNode node) => node.ToJsonString(Options);
}
