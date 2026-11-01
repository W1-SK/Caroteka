namespace Caroteka.Api.Features.Campaigns;

public sealed record DmNoteDto
{
    public required Guid Id { get; init; }

    public required Guid CampaignId { get; init; }

    public required string Title { get; init; }

    public required string Content { get; init; }

    public required string Visibility { get; init; }

    public Guid? SharedWithUserId { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}

public sealed record CreateDmNoteRequest
{
    public string Title { get; init; } = string.Empty;

    public string Content { get; init; } = string.Empty;

    public string Visibility { get; init; } = "DmOnly";

    public Guid? SharedWithUserId { get; init; }
}

public sealed record UpdateDmNoteRequest
{
    public string Title { get; init; } = string.Empty;

    public string Content { get; init; } = string.Empty;

    public string Visibility { get; init; } = "DmOnly";

    public Guid? SharedWithUserId { get; init; }
}
