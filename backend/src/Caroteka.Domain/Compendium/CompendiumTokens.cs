using System.Text.RegularExpressions;

namespace Caroteka.Domain.Compendium;

// Multi-value filter columns hold canonical English tokens ("wizard", "fire") independent of the
// record language, so one filter value works for both Czech and English records.
public static partial class CompendiumTokens
{
    public static string[] Normalize(IEnumerable<string>? tokens, string field)
    {
        if (tokens is null)
        {
            return [];
        }

        var normalized = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            var value = token?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(value) || !TokenPattern().IsMatch(value))
            {
                throw new DomainException($"'{token}' is not a valid canonical token for {field}.");
            }

            normalized.Add(value);
        }

        return [.. normalized];
    }

    [GeneratedRegex("^[a-z0-9]+(?:[ '-][a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();
}
