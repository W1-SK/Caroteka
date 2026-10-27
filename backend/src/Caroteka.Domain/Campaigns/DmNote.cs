namespace Caroteka.Domain.Campaigns;

public sealed class DmNote
{
    public const int TitleMaxLength = 150;
    public const int ContentMaxLength = 8000;

    private DmNote()
    {
    }

    public Guid Id { get; private set; }

    public Guid CampaignId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Content { get; private set; } = string.Empty;

    public NoteVisibility Visibility { get; private set; }

    public Guid? RelatedCharacterId { get; private set; }

    public Guid? RelatedUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static DmNote Create(
        Guid campaignId,
        Guid authorUserId,
        string title,
        string? content,
        DateTimeOffset createdAt,
        Guid? relatedCharacterId = null,
        Guid? relatedUserId = null)
    {
        if (campaignId == Guid.Empty)
        {
            throw new DomainException("Campaign ID must not be empty.");
        }

        if (authorUserId == Guid.Empty)
        {
            throw new DomainException("Author user ID must not be empty.");
        }

        return new DmNote
        {
            Id = Guid.CreateVersion7(),
            CampaignId = campaignId,
            AuthorUserId = authorUserId,
            Title = ValidateTitle(title),
            Content = ValidateContent(content),
            Visibility = NoteVisibility.DmOnly,
            RelatedCharacterId = relatedCharacterId,
            RelatedUserId = relatedUserId,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };
    }

    public void UpdateContent(string title, string? content, DateTimeOffset updatedAt)
    {
        Title = ValidateTitle(title);
        Content = ValidateContent(content);
        UpdatedAt = updatedAt;
    }

    public void ShareWithPlayer(Guid userId, DateTimeOffset updatedAt)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("A valid player user ID is required when sharing a note with a player.");
        }

        RelatedUserId = userId;
        Visibility = NoteVisibility.SharedWithPlayer;
        UpdatedAt = updatedAt;
    }

    public void MakePublic(DateTimeOffset updatedAt)
    {
        RelatedUserId = null;
        Visibility = NoteVisibility.Public;
        UpdatedAt = updatedAt;
    }

    public void MakePrivate(DateTimeOffset updatedAt)
    {
        RelatedUserId = null;
        Visibility = NoteVisibility.DmOnly;
        UpdatedAt = updatedAt;
    }

    public void ApplyVisibility(string? rawVisibility, Guid? sharedWithUserId, DateTimeOffset updatedAt)
    {
        var visibility = ParseVisibility(rawVisibility, sharedWithUserId);
        switch (visibility)
        {
            case NoteVisibility.Public:
                MakePublic(updatedAt);
                break;
            case NoteVisibility.SharedWithPlayer:
                ShareWithPlayer(sharedWithUserId!.Value, updatedAt);
                break;
            default:
                MakePrivate(updatedAt);
                break;
        }
    }

    public static bool TryParseVisibility(string? rawVisibility, Guid? sharedWithUserId, out NoteVisibility visibility)
    {
        if (string.Equals(rawVisibility?.Trim(), "Shared", StringComparison.OrdinalIgnoreCase))
        {
            visibility = sharedWithUserId is { } id && id != Guid.Empty
                ? NoteVisibility.SharedWithPlayer
                : NoteVisibility.Public;
            return true;
        }

        if (Enum.TryParse<NoteVisibility>(rawVisibility?.Trim(), ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed))
        {
            if (parsed == NoteVisibility.SharedWithPlayer && (sharedWithUserId is null || sharedWithUserId == Guid.Empty))
            {
                visibility = default;
                return false;
            }

            visibility = parsed;
            return true;
        }

        visibility = default;
        return false;
    }

    public static NoteVisibility ParseVisibility(string? rawVisibility, Guid? sharedWithUserId)
    {
        if (!TryParseVisibility(rawVisibility, sharedWithUserId, out var visibility))
        {
            if (string.Equals(rawVisibility?.Trim(), nameof(NoteVisibility.SharedWithPlayer), StringComparison.OrdinalIgnoreCase))
            {
                throw new DomainException("SharedWithPlayer visibility requires a non-empty target user ID.");
            }

            throw new DomainException($"Invalid DM note visibility '{rawVisibility}'.");
        }

        return visibility;
    }

    public bool IsVisibleTo(Guid userId)
    {
        if (userId == AuthorUserId)
        {
            return true;
        }

        return Visibility switch
        {
            NoteVisibility.Public => true,
            NoteVisibility.SharedWithPlayer => RelatedUserId == userId,
            _ => false,
        };
    }

    private static string ValidateTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("DM note title must not be empty.");
        }

        var trimmed = title.Trim();
        if (trimmed.Length > TitleMaxLength)
        {
            throw new DomainException($"DM note title must be at most {TitleMaxLength} characters long.");
        }

        return trimmed;
    }

    private static string ValidateContent(string? content)
    {
        var value = content ?? string.Empty;
        if (value.Length > ContentMaxLength)
        {
            throw new DomainException($"DM note content must be at most {ContentMaxLength} characters long.");
        }

        return value;
    }
}
