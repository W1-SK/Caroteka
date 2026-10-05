using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Caroteka.Domain.Compendium;

// Keys have the shape "<slug>|<source>", e.g. "fireball|phb". Homebrew uses the owner as its
// source ("my-spell|hb:<ownerUserId>") so a user's entry can never collide with official content
// or with another user's entry of the same name.
public static partial class CompendiumKey
{
    public const int MaxLength = 200;
    public const string HomebrewSourcePrefix = "hb:";

    // Lowercase, diacritics stripped, every run of other characters collapsed to '-'. Apostrophes,
    // '+' and '.' survive because they tell names apart ("+1 Longsword", "Tasha's Hideous Laughter").
    // The '_' and '%' wildcards of SQL LIKE can never appear, which the homebrew key CHECK relies on.
    public static string Slugify(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var builder = new StringBuilder(name.Length);
        var pendingSeparator = false;
        foreach (var character in name.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var normalized = character == '’' ? '\'' : character;
            if (normalized is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '\'' or '+' or '.')
            {
                if (pendingSeparator && builder.Length > 0)
                {
                    builder.Append('-');
                }

                builder.Append(normalized);
                pendingSeparator = false;
            }
            else
            {
                pendingSeparator = true;
            }
        }

        var slug = builder.ToString();
        return SlugPattern().IsMatch(slug)
            ? slug
            : throw new DomainException($"Name '{name}' does not produce a usable key.");
    }

    public static string ForHomebrew(string slug, Guid ownerUserId)
    {
        if (ownerUserId == Guid.Empty)
        {
            throw new DomainException("Homebrew owner must be a real user id.");
        }

        var key = $"{slug}|{HomebrewSourcePrefix}{ownerUserId:D}";
        Validate(key);
        return key;
    }

    public static bool IsHomebrew(string key) =>
        TrySplit(key, out _, out var source) && source.StartsWith(HomebrewSourcePrefix, StringComparison.Ordinal);

    internal static void Validate(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new DomainException("Compendium key must not be empty.");
        }

        if (key.Length > MaxLength)
        {
            throw new DomainException($"Compendium key must be at most {MaxLength} characters long.");
        }

        if (!TrySplit(key, out var slug, out var source) || !SlugPattern().IsMatch(slug) || !IsValidSource(source))
        {
            throw new DomainException(
                $"Compendium key '{key}' must have the form '<slug>|<source>' using lowercase letters, digits and ' + . -.");
        }
    }

    internal static void ValidateOwnership(string key, Guid? ownerUserId)
    {
        var expectedHomebrew = ownerUserId is not null;
        if (IsHomebrew(key) != expectedHomebrew)
        {
            throw new DomainException(expectedHomebrew
                ? $"Homebrew key '{key}' must end with '|{HomebrewSourcePrefix}<ownerUserId>'."
                : $"Official key '{key}' must not use the homebrew source '{HomebrewSourcePrefix}'.");
        }

        if (expectedHomebrew && !key.EndsWith($"|{HomebrewSourcePrefix}{ownerUserId:D}", StringComparison.Ordinal))
        {
            throw new DomainException($"Homebrew key '{key}' does not belong to owner '{ownerUserId:D}'.");
        }
    }

    private static bool IsValidSource(string source)
    {
        if (!source.StartsWith(HomebrewSourcePrefix, StringComparison.Ordinal))
        {
            return SourcePattern().IsMatch(source);
        }

        // Only the canonical lowercase "D" format, so the key matches owner_user_id::text in the database CHECK.
        var owner = source[HomebrewSourcePrefix.Length..];
        return Guid.TryParseExact(owner, "D", out var id) && string.Equals(id.ToString("D"), owner, StringComparison.Ordinal);
    }

    private static bool TrySplit(string key, out string slug, out string source)
    {
        var separator = key.IndexOf('|', StringComparison.Ordinal);
        if (separator <= 0 || separator == key.Length - 1 || key.IndexOf('|', separator + 1) >= 0)
        {
            slug = source = string.Empty;
            return false;
        }

        slug = key[..separator];
        source = key[(separator + 1)..];
        return true;
    }

    [GeneratedRegex("^[a-z0-9+][a-z0-9'+.-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();

    [GeneratedRegex("^[a-z0-9][a-z0-9.-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SourcePattern();
}
