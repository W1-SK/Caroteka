namespace Caroteka.Domain.Compendium;

public sealed class Item : CompendiumEntry
{
    private Item()
    {
    }

    public Item(
        CompendiumEntryHeader header,
        string itemType,
        string itemTypeToken,
        string rarity,
        string rarityToken,
        bool requiresAttunement,
        string? attunementRequirement = null,
        decimal? weight = null,
        long? valueInCopper = null,
        string? damage = null,
        IEnumerable<string>? properties = null,
        string? propertiesDisplay = null)
        : base(CompendiumCategory.Item, header) =>
        Apply(itemType, itemTypeToken, rarity, rarityToken, requiresAttunement, attunementRequirement, weight,
            valueInCopper, damage, properties, propertiesDisplay);

    public string ItemType { get; private set; } = null!;

    public string ItemTypeToken { get; private set; } = null!;

    public string Rarity { get; private set; } = null!;

    public string RarityToken { get; private set; } = null!;

    public bool RequiresAttunement { get; private set; }

    public string? AttunementRequirement { get; private set; }

    public decimal? Weight { get; private set; }

    public long? ValueInCopper { get; private set; }

    public string? Damage { get; private set; }

    public IReadOnlyList<string> Properties { get; private set; } = [];

    public string? PropertiesDisplay { get; private set; }

    public void Update(
        CompendiumEntryHeader header,
        string itemType,
        string itemTypeToken,
        string rarity,
        string rarityToken,
        bool requiresAttunement,
        string? attunementRequirement = null,
        decimal? weight = null,
        long? valueInCopper = null,
        string? damage = null,
        IEnumerable<string>? properties = null,
        string? propertiesDisplay = null)
    {
        UpdateHeader(header);
        Apply(itemType, itemTypeToken, rarity, rarityToken, requiresAttunement, attunementRequirement, weight,
            valueInCopper, damage, properties, propertiesDisplay);
    }

    private void Apply(
        string itemType,
        string itemTypeToken,
        string rarity,
        string rarityToken,
        bool requiresAttunement,
        string? attunementRequirement,
        decimal? weight,
        long? valueInCopper,
        string? damage,
        IEnumerable<string>? properties,
        string? propertiesDisplay)
    {
        if (!requiresAttunement && !string.IsNullOrWhiteSpace(attunementRequirement))
        {
            throw new DomainException($"{nameof(AttunementRequirement)} requires {nameof(RequiresAttunement)}.");
        }

        ItemType = Required(itemType, nameof(ItemType), 100);
        ItemTypeToken = CompendiumTokens.NormalizeOne(itemTypeToken, nameof(ItemTypeToken));
        Rarity = Required(rarity, nameof(Rarity), 50);
        RarityToken = CompendiumTokens.NormalizeOne(rarityToken, nameof(RarityToken));
        RequiresAttunement = requiresAttunement;
        AttunementRequirement = Optional(attunementRequirement, nameof(AttunementRequirement));
        Weight = NonNegative(weight, nameof(Weight));
        ValueInCopper = NonNegative(valueInCopper, nameof(ValueInCopper));
        Damage = Optional(damage, nameof(Damage));
        Properties = CompendiumTokens.Normalize(properties, nameof(Properties));
        PropertiesDisplay = Optional(propertiesDisplay, nameof(PropertiesDisplay));
    }
}
