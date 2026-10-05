namespace Caroteka.Domain.Compendium;

public sealed class Item : CompendiumEntry
{
    private Item()
    {
    }

    public Item(
        CompendiumEntryHeader header,
        string itemType,
        string rarity,
        bool requiresAttunement,
        string? attunementRequirement = null,
        decimal? weight = null,
        long? valueInCopper = null,
        string? damage = null,
        IEnumerable<string>? properties = null,
        string? propertiesDisplay = null)
        : base(CompendiumCategory.Item, header)
    {
        ItemType = Required(itemType, nameof(ItemType), 100);
        Rarity = Required(rarity, nameof(Rarity), 50);
        if (!requiresAttunement && !string.IsNullOrWhiteSpace(attunementRequirement))
        {
            throw new DomainException($"{nameof(AttunementRequirement)} requires {nameof(RequiresAttunement)}.");
        }

        RequiresAttunement = requiresAttunement;
        AttunementRequirement = Optional(attunementRequirement, nameof(AttunementRequirement));
        Weight = NonNegative(weight, nameof(Weight));
        ValueInCopper = NonNegative(valueInCopper, nameof(ValueInCopper));
        Damage = Optional(damage, nameof(Damage));
        Properties = CompendiumTokens.Normalize(properties, nameof(Properties));
        PropertiesDisplay = Optional(propertiesDisplay, nameof(PropertiesDisplay));
    }

    public string ItemType { get; private set; } = null!;

    public string Rarity { get; private set; } = null!;

    public bool RequiresAttunement { get; private set; }

    public string? AttunementRequirement { get; private set; }

    public decimal? Weight { get; private set; }

    public long? ValueInCopper { get; private set; }

    public string? Damage { get; private set; }

    public IReadOnlyList<string> Properties { get; private set; } = [];

    public string? PropertiesDisplay { get; private set; }
}
