namespace Caroteka.Domain.Compendium;

public sealed class Feat : CompendiumEntry
{
    private Feat()
    {
    }

    public Feat(CompendiumEntryHeader header, string? category = null, string? prerequisite = null)
        : base(CompendiumCategory.Feat, header) =>
        Apply(category, prerequisite);

    public string? Category { get; private set; }

    public string? Prerequisite { get; private set; }

    public void Update(CompendiumEntryHeader header, string? category = null, string? prerequisite = null)
    {
        UpdateHeader(header);
        Apply(category, prerequisite);
    }

    private void Apply(string? category, string? prerequisite)
    {
        Category = Optional(category, nameof(Category), 50);
        Prerequisite = Optional(prerequisite, nameof(Prerequisite));
    }
}
