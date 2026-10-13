namespace Caroteka.Api.Features.Compendium.Search;

// Read model over the compendium_search_index view (one row per record of all ten collections).
public sealed class CompendiumSearchEntry
{
    public Guid Id { get; private set; }

    public string Category { get; private set; } = null!;

    public string Key { get; private set; } = null!;

    public string Language { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? OriginalName { get; private set; }

    public string Source { get; private set; } = null!;

    public bool IsSrd { get; private set; }

    public Guid? OwnerUserId { get; private set; }

    public string? Badge { get; private set; }
}
