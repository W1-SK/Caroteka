using System.ComponentModel;

namespace Caroteka.Api.Features.Compendium;

public abstract record CompendiumEntryDto
{
    public required Guid Id { get; init; }

    [Description("Stable identifier shared by all translations of the record, e.g. fireball|phb.")]
    public required string Key { get; init; }

    [Description("Language of this record: cs or en.")]
    public required string Language { get; init; }

    public required string Name { get; init; }

    [Description("English name of a translated record.")]
    public string? OriginalName { get; init; }

    public required string Source { get; init; }

    public int? Page { get; init; }

    [Description("Full source record (5e.tools JSON as a string) for rendering the statblock. "
        + "Returned only by the detail endpoint; always null in lists.")]
    public string? DataJson { get; init; }

    [Description("Markdown text of the record (CommonMark with GFM tables), rendered from the source data; render it with raw HTML disabled. "
        + "Links have the form /{category}/{id} with the collection segments of /search. Filled by the detail endpoint only; always null in lists.")]
    public string? Description { get; init; }
}
