namespace Caroteka.Domain.Compendium;

public static class SpellSchools
{
    public static readonly IReadOnlyList<string> All =
        ["Abjuration", "Conjuration", "Divination", "Enchantment", "Evocation", "Illusion", "Necromancy", "Transmutation"];

    public static bool TryNormalize(string? school, out string name)
    {
        var trimmed = school?.Trim();
        name = All.FirstOrDefault(candidate => string.Equals(candidate, trimmed, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
        return name.Length > 0;
    }

    // The same token the importer derives from the 5e.tools school, so filters treat both alike.
    public static string Token(string name) => name.ToLowerInvariant();
}
