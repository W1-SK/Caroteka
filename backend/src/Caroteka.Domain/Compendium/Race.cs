namespace Caroteka.Domain.Compendium;

public sealed class Race : CompendiumEntry
{
    private Race()
    {
    }

    public Race(CompendiumEntryHeader header, string size, string speed, string? abilityBonuses = null)
        : base(CompendiumCategory.Race, header)
    {
        Size = Required(size, nameof(Size), 50);
        Speed = Required(speed, nameof(Speed));
        AbilityBonuses = Optional(abilityBonuses, nameof(AbilityBonuses));
    }

    public string Size { get; private set; } = null!;

    public string Speed { get; private set; } = null!;

    public string? AbilityBonuses { get; private set; }
}
