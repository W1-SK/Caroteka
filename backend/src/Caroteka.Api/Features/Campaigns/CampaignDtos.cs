using System.ComponentModel;
using Caroteka.Api.Features.Characters;

namespace Caroteka.Api.Features.Campaigns;

public sealed record CampaignListItemDto
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required Guid DungeonMasterUserId { get; init; }

    public required int MemberCount { get; init; }

    public required string CallerRole { get; init; }

    public required bool IsActive { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}

public sealed record CampaignMemberDto
{
    public required Guid UserId { get; init; }

    public required string UserName { get; init; }

    public required string MemberRole { get; init; }

    public Guid? CharacterId { get; init; }

    public string? CharacterName { get; init; }

    public required bool AllowsDmStatEdits { get; init; }

    public required DateTimeOffset JoinedAt { get; init; }
}

public sealed record QuestDto
{
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public required string Status { get; init; }

    public required bool IsVisibleToPlayers { get; init; }

    public string? RewardDescription { get; init; }

    public int? RewardGoldPieces { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}

public sealed record SessionLogDto
{
    public required Guid Id { get; init; }

    public required int SequenceNumber { get; init; }

    public required string Recap { get; init; }

    public required DateOnly SessionDate { get; init; }

    public required IReadOnlyList<string> ParticipantCharacterNames { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}

public sealed record CampaignDetailDto
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required string Setting { get; init; }

    public required Guid DungeonMasterUserId { get; init; }

    public required string DungeonMasterName { get; init; }

    public string? InviteCode { get; init; }

    public required bool IsActive { get; init; }

    public required IReadOnlyList<CampaignMemberDto> Members { get; init; }

    public required IReadOnlyList<QuestDto> Quests { get; init; }

    public required IReadOnlyList<SessionLogDto> SessionLogs { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}

public sealed record CampaignInvitePreviewDto
{
    public required Guid CampaignId { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required string Setting { get; init; }

    public required string DungeonMasterName { get; init; }

    public required int MemberCount { get; init; }
}

public sealed record RegenerateInviteResponse(string InviteCode);

public sealed record CreateCampaignRequest
{
    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string? Setting { get; init; }
}

public sealed record UpdateCampaignRequest
{
    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string? Setting { get; init; }

    public bool IsActive { get; init; }
}

public sealed record JoinCampaignRequest
{
    public string InviteCode { get; init; } = string.Empty;

    public Guid? CharacterId { get; init; }
}

public sealed record UpdateDmStatEditsRequest
{
    // Nullable so a missing property fails validation instead of silently meaning false.
    [Description("Required. true lets the campaign DM change this member's character hit points; false withdraws it.")]
    public bool? AllowsDmStatEdits { get; init; }
}
