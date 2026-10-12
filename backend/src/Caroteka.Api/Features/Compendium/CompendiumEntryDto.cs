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

    [Description("The full 5e.tools record as a JSON string, for rendering the statblock.")]
    public required string DataJson { get; init; }
}
