namespace Caroteka.Domain.Compendium;

public sealed class Adventure : CompendiumEntry
{
    public const int MinCharacterLevel = 1;
    public const int MaxCharacterLevel = 20;

    private Adventure()
    {
    }

    public Adventure(
        CompendiumEntryHeader header,
        string code,
        string? storyline = null,
        int? minLevel = null,
        int? maxLevel = null,
        DateOnly? published = null,
        string? author = null)
        : base(CompendiumCategory.Adventure, header) =>
        Apply(code, storyline, minLevel, maxLevel, published, author);

    public string Code { get; private set; } = null!;

    public string? Storyline { get; private set; }

    public int? MinLevel { get; private set; }

    public int? MaxLevel { get; private set; }

    public DateOnly? Published { get; private set; }

    public string? Author { get; private set; }

    public void Update(
        CompendiumEntryHeader header,
        string code,
        string? storyline = null,
        int? minLevel = null,
        int? maxLevel = null,
        DateOnly? published = null,
        string? author = null)
    {
        UpdateHeader(header);
        Apply(code, storyline, minLevel, maxLevel, published, author);
    }

    private void Apply(string code, string? storyline, int? minLevel, int? maxLevel, DateOnly? published, string? author)
    {
        if (minLevel is not null)
        {
            InRange(minLevel.Value, nameof(MinLevel), MinCharacterLevel, MaxCharacterLevel);
        }

        if (maxLevel is not null)
        {
            InRange(maxLevel.Value, nameof(MaxLevel), MinCharacterLevel, MaxCharacterLevel);
        }

        if (minLevel > maxLevel)
        {
            throw new DomainException($"{nameof(MinLevel)} must not be greater than {nameof(MaxLevel)}.");
        }

        Code = Required(code, nameof(Code), 50);
        Storyline = Optional(storyline, nameof(Storyline), 200);
        MinLevel = minLevel;
        MaxLevel = maxLevel;
        Published = published;
        Author = Optional(author, nameof(Author), 200);
    }
}
