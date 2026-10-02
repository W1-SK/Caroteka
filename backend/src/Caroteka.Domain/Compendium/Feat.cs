namespace Caroteka.Domain.Compendium;

public sealed class Feat : CompendiumEntry
{
    private Feat()
    {
    }

    public Feat(CompendiumEntryHeader header, string? category = null, string? prerequisite = null)
        : base(CompendiumCategory.Feat, header)
    {
        Category = Optional(category, nameof(Category), 50);
        Prerequisite = Optional(prerequisite, nameof(Prerequisite));
    }

    public string? Category { get; private set; }

    public string? Prerequisite { get; private set; }
}
