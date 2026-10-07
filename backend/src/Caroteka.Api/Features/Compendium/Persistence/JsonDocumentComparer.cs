using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Caroteka.Api.Features.Compendium.Persistence;

internal sealed class JsonDocumentComparer : ValueComparer<string>
{
    public static readonly JsonDocumentComparer Instance = new();

    private JsonDocumentComparer()
        : base((left, right) => AreEqual(left, right), value => 0, value => value)
    {
    }

    private static bool AreEqual(string? left, string? right)
    {
        if (ReferenceEquals(left, right) || string.Equals(left, right, StringComparison.Ordinal))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        return JsonNode.DeepEquals(JsonNode.Parse(left), JsonNode.Parse(right));
    }
}
