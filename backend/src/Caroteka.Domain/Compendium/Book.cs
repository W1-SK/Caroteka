namespace Caroteka.Domain.Compendium;

public sealed class Book : CompendiumEntry
{
    private Book()
    {
    }

    public Book(
        CompendiumEntryHeader header,
        string code,
        string? bookGroup = null,
        DateOnly? published = null,
        string? author = null)
        : base(CompendiumCategory.Book, header) =>
        Apply(code, bookGroup, published, author);

    public string Code { get; private set; } = null!;

    public string? BookGroup { get; private set; }

    public DateOnly? Published { get; private set; }

    public string? Author { get; private set; }

    public void Update(
        CompendiumEntryHeader header,
        string code,
        string? bookGroup = null,
        DateOnly? published = null,
        string? author = null)
    {
        UpdateHeader(header);
        Apply(code, bookGroup, published, author);
    }

    private void Apply(string code, string? bookGroup, DateOnly? published, string? author)
    {
        Code = Required(code, nameof(Code), 50);
        BookGroup = Optional(bookGroup, nameof(BookGroup), 50);
        Published = published;
        Author = Optional(author, nameof(Author), 200);
    }
}
