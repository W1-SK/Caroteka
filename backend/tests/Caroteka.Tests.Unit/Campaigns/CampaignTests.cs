using Caroteka.Domain;
using Caroteka.Domain.Campaigns;

namespace Caroteka.Tests.Unit.Campaigns;

public class CampaignTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_registers_dungeon_master_as_member()
    {
        var dmId = Guid.CreateVersion7();
        var campaign = Campaign.Create(dmId, "Curse of Strahd", "Gothic horror", "Barovia", "CARO-ABCDEF01", Now);

        campaign.Id.Version.ShouldBe(7);
        campaign.IsActive.ShouldBeTrue();
        campaign.Members.Count.ShouldBe(1);
        campaign.Members.Single().UserId.ShouldBe(dmId);
        campaign.Members.Single().MemberRole.ShouldBe(CampaignMemberRole.DungeonMaster);
    }

    [Fact]
    public void AddMember_blocks_inactive_campaigns_and_duplicates()
    {
        var dmId = Guid.CreateVersion7();
        var playerId = Guid.CreateVersion7();
        var campaign = Campaign.Create(dmId, "Test Campaign", null, null, "CARO-11223344", Now);

        campaign.AddMember(playerId, CampaignMemberRole.Player, Now.AddMinutes(1));
        Should.Throw<DomainException>(() => campaign.AddMember(playerId, CampaignMemberRole.Player, Now.AddMinutes(2)));

        campaign.UpdateDetails("Test Campaign", null, isActive: false, Now.AddMinutes(3));
        Should.Throw<DomainException>(() => campaign.AddMember(Guid.CreateVersion7(), CampaignMemberRole.Player, Now.AddMinutes(4)));
    }

    [Fact]
    public void RemoveMember_forbids_removing_dungeon_master()
    {
        var dmId = Guid.CreateVersion7();
        var campaign = Campaign.Create(dmId, "Test", null, null, "CARO-11223344", Now);

        Should.Throw<DomainException>(() => campaign.RemoveMember(dmId));
    }

    [Fact]
    public void CanDungeonMasterEditStats_requires_explicit_player_consent()
    {
        var dmId = Guid.CreateVersion7();
        var playerId = Guid.CreateVersion7();
        var campaign = Campaign.Create(dmId, "Test", null, null, "CARO-11223344", Now);
        var member = campaign.AddMember(playerId, CampaignMemberRole.Player, Now.AddMinutes(1));

        campaign.CanDungeonMasterEditStats(dmId, playerId).ShouldBeFalse();

        member.GrantDmStatEditPermission();
        campaign.CanDungeonMasterEditStats(dmId, playerId).ShouldBeTrue();
        campaign.CanDungeonMasterEditStats(Guid.CreateVersion7(), playerId).ShouldBeFalse();

        member.RevokeDmStatEditPermission();
        campaign.CanDungeonMasterEditStats(dmId, playerId).ShouldBeFalse();
    }

    [Theory]
    [InlineData(CampaignMemberRole.DungeonMaster)]
    [InlineData(CampaignMemberRole.Spectator)]
    public void Only_players_can_grant_or_revoke_dm_stat_edits(CampaignMemberRole role)
    {
        var member = CampaignMember.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), role, Now);

        Should.Throw<DomainException>(member.GrantDmStatEditPermission);
        Should.Throw<DomainException>(member.RevokeDmStatEditPermission);
        member.AllowsDmStatEdits.ShouldBeFalse();
    }

    [Fact]
    public void DmNote_maps_shared_alias_based_on_target_user_presence()
    {
        var campaignId = Guid.CreateVersion7();
        var dmId = Guid.CreateVersion7();
        var playerId = Guid.CreateVersion7();
        var otherPlayerId = Guid.CreateVersion7();

        var note = DmNote.Create(campaignId, dmId, "Secret Plot", "Content", Now);
        note.Visibility.ShouldBe(NoteVisibility.DmOnly);
        note.IsVisibleTo(playerId).ShouldBeFalse();

        note.ApplyVisibility("Shared", null, Now.AddMinutes(1));
        note.Visibility.ShouldBe(NoteVisibility.Public);
        note.RelatedUserId.ShouldBeNull();
        note.IsVisibleTo(playerId).ShouldBeTrue();
        note.IsVisibleTo(otherPlayerId).ShouldBeTrue();

        note.ApplyVisibility("shared", playerId, Now.AddMinutes(2));
        note.Visibility.ShouldBe(NoteVisibility.SharedWithPlayer);
        note.RelatedUserId.ShouldBe(playerId);
        note.IsVisibleTo(playerId).ShouldBeTrue();
        note.IsVisibleTo(otherPlayerId).ShouldBeFalse();

        note.ApplyVisibility("DmOnly", playerId, Now.AddMinutes(3));
        note.Visibility.ShouldBe(NoteVisibility.DmOnly);
        note.RelatedUserId.ShouldBeNull();
        note.IsVisibleTo(playerId).ShouldBeFalse();
        note.IsVisibleTo(dmId).ShouldBeTrue();
    }

    [Fact]
    public void DmNote_rejects_shared_with_player_without_target_user_and_invalid_values()
    {
        var note = DmNote.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), "Title", "Body", Now);

        Should.Throw<DomainException>(() => note.ApplyVisibility("SharedWithPlayer", null, Now.AddMinutes(1)));
        Should.Throw<DomainException>(() => note.ApplyVisibility("Unknown", null, Now.AddMinutes(1)));
    }
}
