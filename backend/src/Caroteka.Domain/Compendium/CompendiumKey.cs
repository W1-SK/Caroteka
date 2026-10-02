namespace Caroteka.Domain.Compendium;

// Keys have the shape "<slug>|<source>", e.g. "fireball|phb". Homebrew uses the owner as its
// source ("my-spell|hb:<ownerUserId>") so a user's entry can never collide with official content
// or with another user's entry of the same name.
public static class CompendiumKey
{
    public const int MaxLength = 200;
    public const string HomebrewSourcePrefix = "hb:";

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

        if (!string.Equals(key, key.ToLowerInvariant(), StringComparison.Ordinal))
        {
            throw new DomainException($"Compendium key '{key}' must be lowercase.");
        }

        if (!TrySplit(key, out var slug, out var source)
            || slug.Trim().Length != slug.Length
            || source.Trim().Length != source.Length)
        {
            throw new DomainException($"Compendium key '{key}' must have the form '<slug>|<source>'.");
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
}
