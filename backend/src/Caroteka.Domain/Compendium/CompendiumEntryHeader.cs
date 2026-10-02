namespace Caroteka.Domain.Compendium;

public sealed record CompendiumEntryHeader(
    string Key,
    string Language,
    string Name,
    string? OriginalName,
    string Source,
    int? Page,
    ContentOrigin ContentOrigin,
    bool IsSrd,
    Guid? OwnerUserId,
    string DataJson);
