using System.Text.Json;

namespace Caroteka.Domain.Compendium;

public abstract class CompendiumEntry
{
    public const int NameMaxLength = 300;
    public const int SourceMaxLength = 50;

    protected CompendiumEntry()
    {
    }

    protected CompendiumEntry(CompendiumCategory category, CompendiumEntryHeader header)
        : this(header, () => CompendiumId.Create(category, header.Key, header.Language))
    {
    }

    // User-created homebrew is never re-imported, so it gets a random id instead of the deterministic one:
    // its key is derived from that id and therefore cannot be known in advance.
    protected CompendiumEntry(CompendiumEntryHeader header, Guid id)
        : this(header, () => id)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Compendium id must not be empty.");
        }

        if (header.OwnerUserId is null)
        {
            throw new DomainException("Only homebrew content can have an explicit id.");
        }
    }

    private CompendiumEntry(CompendiumEntryHeader header, Func<Guid> id)
    {
        ArgumentNullException.ThrowIfNull(header);

        CompendiumKey.Validate(header.Key);

        if (!CompendiumLanguage.IsSupported(header.Language))
        {
            throw new DomainException($"Language '{header.Language}' is not supported.");
        }

        Id = id();
        Key = header.Key;
        Language = header.Language;
        OwnerUserId = header.OwnerUserId;
        ApplyHeader(header);
    }

    public Guid Id { get; private set; }

    public string Key { get; private set; } = null!;

    public string Language { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? OriginalName { get; private set; }

    public string Source { get; private set; } = null!;

    public int? Page { get; private set; }

    public bool IsSrd { get; private set; }

    public ContentOrigin ContentOrigin { get; private set; }

    public Guid? OwnerUserId { get; private set; }

    public string DataJson { get; private set; } = null!;

    // Markdown rendered from DataJson by the importer, so the API never has to interpret 5e.tools markup.
    public string? DescriptionMd { get; private set; }

    public void SetDescription(string? markdown) =>
        DescriptionMd = string.IsNullOrWhiteSpace(markdown) ? null : markdown;

    // Identity (key, language) and ownership are fixed at creation: they determine the id, and an
    // update must never move a record between users or turn official content into homebrew.
    protected void UpdateHeader(CompendiumEntryHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);

        if (!string.Equals(header.Key, Key, StringComparison.Ordinal)
            || !string.Equals(header.Language, Language, StringComparison.Ordinal))
        {
            throw new DomainException($"An update cannot change the key or language of '{Key}' ({Language}).");
        }

        if (header.OwnerUserId != OwnerUserId)
        {
            throw new DomainException($"An update cannot change the owner of '{Key}'.");
        }

        ApplyHeader(header);
    }

    private void ApplyHeader(CompendiumEntryHeader header)
    {
        EnsureProvenance(header.Key, header.ContentOrigin, header.IsSrd, header.OwnerUserId);

        Name = Required(header.Name, nameof(Name), NameMaxLength);
        OriginalName = Optional(header.OriginalName, nameof(OriginalName), NameMaxLength);
        Source = Required(header.Source, nameof(Source), SourceMaxLength);
        Page = header.Page is null or > 0
            ? header.Page
            : throw new DomainException("Page must be a positive number.");
        ContentOrigin = header.ContentOrigin;
        IsSrd = header.IsSrd;
        DataJson = ValidJson(header.DataJson);
    }

    private static string ValidJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new DomainException("Data JSON must not be empty.");
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? json
                : throw new DomainException("Data JSON must be a JSON object.");
        }
        catch (JsonException exception)
        {
            throw new DomainException("Data JSON is not valid JSON.", exception);
        }
    }

    private static void EnsureProvenance(string key, ContentOrigin origin, bool isSrd, Guid? ownerUserId)
    {
        if (!Enum.IsDefined(origin))
        {
            throw new DomainException($"Content origin '{origin}' is not supported.");
        }

        // SRD content is flagged in both directions so that a public SRD-only deployment can rely on
        // is_srd alone: Full and Homebrew records can never leak through that filter.
        if (isSrd != (origin == ContentOrigin.Srd))
        {
            throw new DomainException(isSrd
                ? $"Only content with origin '{ContentOrigin.Srd}' can be marked as SRD."
                : $"Content with origin '{ContentOrigin.Srd}' must be marked as SRD.");
        }

        if ((origin == ContentOrigin.Homebrew) != (ownerUserId is not null))
        {
            throw new DomainException(ownerUserId is null
                ? "Homebrew content must have an owner."
                : "Only homebrew content can have an owner.");
        }

        if (ownerUserId == Guid.Empty)
        {
            throw new DomainException("Homebrew owner must be a real user id.");
        }

        CompendiumKey.ValidateOwnership(key, ownerUserId);
    }

    protected static string Required(string? value, string field, int? maxLength = null)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{field} must not be empty.");
        }

        return Optional(value, field, maxLength)!;
    }

    protected static string? Optional(string? value, string field, int? maxLength = null)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (maxLength is not null && trimmed.Length > maxLength)
        {
            throw new DomainException($"{field} must be at most {maxLength} characters long.");
        }

        return trimmed;
    }

    protected static int InRange(int value, string field, int min, int max) =>
        value >= min && value <= max
            ? value
            : throw new DomainException($"{field} must be between {min} and {max}.");

    protected static T? NonNegative<T>(T? value, string field)
        where T : struct, System.Numerics.INumber<T> =>
        value is null || value.Value >= T.Zero
            ? value
            : throw new DomainException($"{field} must not be negative.");
}
