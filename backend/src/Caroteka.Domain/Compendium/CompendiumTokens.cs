using System.Text.RegularExpressions;

namespace Caroteka.Domain.Compendium;

// Filter columns hold canonical English tokens ("wizard", "fire", "evocation") independent of the
// record language, so one filter value works for both Czech and English records.
public static partial class CompendiumTokens
{
    public const int MaxLength = 50;

    public static string NormalizeOne(string? token, string field)
    {
        var value = token?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(value) || value.Length > MaxLength || !TokenPattern().IsMatch(value))
        {
            throw new DomainException($"'{token}' is not a valid canonical token for {field}.");
        }

        return value;
    }

    public static string[] Normalize(IEnumerable<string>? tokens, string field)
    {
        if (tokens is null)
        {
            return [];
        }

        var normalized = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            normalized.Add(NormalizeOne(token, field));
        }

        return [.. normalized];
    }

    [GeneratedRegex("^[a-z0-9]+(?:[ '-][a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();
}
