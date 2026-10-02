namespace Caroteka.Domain.Compendium;

public sealed class CharacterClass : CompendiumEntry
{
    private CharacterClass()
    {
    }

    public CharacterClass(
        CompendiumEntryHeader header,
        string hitDie,
        string primaryAbility,
        IEnumerable<string> savingThrows,
        string savingThrowsDisplay,
        string? spellcastingAbility = null)
        : base(CompendiumCategory.Class, header)
    {
        HitDie = Required(hitDie, nameof(HitDie), 10);
        PrimaryAbility = Required(primaryAbility, nameof(PrimaryAbility), 100);
        SavingThrows = CompendiumTokens.Normalize(savingThrows, nameof(SavingThrows));
        SavingThrowsDisplay = Required(savingThrowsDisplay, nameof(SavingThrowsDisplay));
        SpellcastingAbility = Optional(spellcastingAbility, nameof(SpellcastingAbility), 50);
    }

    public string HitDie { get; private set; } = null!;

    public string PrimaryAbility { get; private set; } = null!;

    public IReadOnlyList<string> SavingThrows { get; private set; } = [];

    public string SavingThrowsDisplay { get; private set; } = null!;

    public string? SpellcastingAbility { get; private set; }
}
