namespace Caroteka.Domain.Compendium;

// What a user can edit on a custom spell; display strings are stored as entered, the school is canonicalized.
public sealed record CustomSpellContent(
    string Name,
    int Level,
    string School,
    string CastingTime,
    string Range,
    string Components,
    string Duration,
    string? Classes,
    bool IsRitual,
    bool RequiresConcentration,
    string? DamageTypes,
    string? SavingThrow,
    string? Description);
