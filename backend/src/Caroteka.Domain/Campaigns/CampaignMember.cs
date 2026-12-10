namespace Caroteka.Domain.Campaigns;

public sealed class CampaignMember
{
    private CampaignMember()
    {
    }

    public Guid Id { get; private set; }

    public Guid CampaignId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid? CharacterId { get; private set; }

    public CampaignMemberRole MemberRole { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public bool AllowsDmStatEdits { get; private set; }

    public static CampaignMember Create(
        Guid campaignId,
        Guid userId,
        CampaignMemberRole memberRole,
        DateTimeOffset joinedAt,
        Guid? characterId = null)
    {
        if (campaignId == Guid.Empty)
        {
            throw new DomainException("Campaign ID must not be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("User ID must not be empty.");
        }

        if (characterId is not null && memberRole != CampaignMemberRole.Player)
        {
            throw new DomainException("Only players can have an assigned character.");
        }

        if (characterId == Guid.Empty)
        {
            throw new DomainException("Character ID must not be empty.");
        }

        return new CampaignMember
        {
            Id = Guid.CreateVersion7(),
            CampaignId = campaignId,
            UserId = userId,
            MemberRole = memberRole,
            CharacterId = characterId,
            JoinedAt = joinedAt,
            AllowsDmStatEdits = false,
        };
    }

    public void AssignCharacter(Guid characterId)
    {
        if (MemberRole != CampaignMemberRole.Player)
        {
            throw new DomainException("Characters can only be assigned to members with the Player role.");
        }

        if (characterId == Guid.Empty)
        {
            throw new DomainException("Character ID must not be empty.");
        }

        CharacterId = characterId;
    }

    public void UnassignCharacter() => CharacterId = null;

    public void GrantDmStatEditPermission()
    {
        if (MemberRole != CampaignMemberRole.Player)
        {
            throw new DomainException("Only players can grant DM stat edit permission.");
        }

        AllowsDmStatEdits = true;
    }

    public void RevokeDmStatEditPermission()
    {
        if (MemberRole != CampaignMemberRole.Player)
        {
            throw new DomainException("Only players can revoke DM stat edit permission.");
        }

        AllowsDmStatEdits = false;
    }

    public bool CanDungeonMasterEditStats() => MemberRole == CampaignMemberRole.Player && AllowsDmStatEdits;

    public void ChangeRole(CampaignMemberRole newRole)
    {
        MemberRole = newRole;
        if (newRole != CampaignMemberRole.Player)
        {
            CharacterId = null;
            AllowsDmStatEdits = false;
        }
    }
}
