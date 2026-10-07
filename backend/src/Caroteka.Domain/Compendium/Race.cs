namespace Caroteka.Domain.Compendium;

public sealed class Race : CompendiumEntry
{
    private Race()
    {
    }

    public Race(CompendiumEntryHeader header, string size, string sizeToken, string speed, string? abilityBonuses = null)
        : base(CompendiumCategory.Race, header) =>
        Apply(size, sizeToken, speed, abilityBonuses);

    public string Size { get; private set; } = null!;

    public string SizeToken { get; private set; } = null!;

    public string Speed { get; private set; } = null!;

    public string? AbilityBonuses { get; private set; }

    public void Update(CompendiumEntryHeader header, string size, string sizeToken, string speed, string? abilityBonuses = null)
    {
        UpdateHeader(header);
        Apply(size, sizeToken, speed, abilityBonuses);
    }

    private void Apply(string size, string sizeToken, string speed, string? abilityBonuses)
    {
        Size = Required(size, nameof(Size), 50);
        SizeToken = CompendiumTokens.NormalizeOne(sizeToken, nameof(SizeToken));
        Speed = Required(speed, nameof(Speed));
        AbilityBonuses = Optional(abilityBonuses, nameof(AbilityBonuses));
    }
}
