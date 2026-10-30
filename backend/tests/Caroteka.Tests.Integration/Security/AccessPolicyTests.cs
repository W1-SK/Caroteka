using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Characters;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Tests.Integration.Security;

public class AccessPolicyTests(PostgresFixture database) : DatabaseTest(database)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Character_visibility_allows_owner_public_and_campaign_dm_only()
    {
        await using var db = CreateDbContext();
        var dm = User.Create("dm@ap.test", "ap_dm", "hash", Now);
        var owner = User.Create("owner@ap.test", "ap_owner", "hash", Now);
        var outsider = User.Create("outsider@ap.test", "ap_outsider", "hash", Now);
        var teammate = User.Create("mate@ap.test", "ap_mate", "hash", Now);
        db.Users.AddRange(dm, owner, outsider, teammate);

        var campaign = Campaign.Create(dm.Id, "AP Campaign", null, null, "CARO-AP000001", Now);
        var privateChar = Character.Create(owner.Id, "Private", "Fighter", "Human", null, null, new AbilityScores(), 10, Now);
        privateChar.AssignToCampaign(campaign.Id, Now);
        campaign.AddMember(owner.Id, CampaignMemberRole.Player, Now, privateChar.Id);
        campaign.AddMember(teammate.Id, CampaignMemberRole.Player, Now);

        var publicChar = Character.Create(owner.Id, "Public", "Bard", "Half-Elf", null, null, new AbilityScores(), 8, Now);
        publicChar.SetVisibility(true, Now);

        db.Campaigns.Add(campaign);
        db.Characters.AddRange(privateChar, publicChar);
        await db.SaveChangesAsync(_cancellationToken);

        var policy = new AccessPolicy(db);

        (await policy.CanViewCharacterAsync(privateChar.Id, owner.Id, _cancellationToken)).ShouldBeTrue();
        (await policy.CanViewCharacterAsync(privateChar.Id, dm.Id, _cancellationToken)).ShouldBeTrue();
        (await policy.CanViewCharacterAsync(privateChar.Id, teammate.Id, _cancellationToken)).ShouldBeFalse();
        (await policy.CanViewCharacterAsync(privateChar.Id, outsider.Id, _cancellationToken)).ShouldBeFalse();
        (await policy.CanViewCharacterAsync(privateChar.Id, null, _cancellationToken)).ShouldBeFalse();

        (await policy.CanViewCharacterAsync(publicChar.Id, null, _cancellationToken)).ShouldBeTrue();
        (await policy.CanViewCharacterAsync(publicChar.Id, outsider.Id, _cancellationToken)).ShouldBeTrue();
    }

    [Fact]
    public async Task Hit_point_edits_by_dm_require_explicit_player_consent()
    {
        await using var db = CreateDbContext();
        var dm = User.Create("dm2@ap.test", "ap_dm2", "hash", Now);
        var otherDm = User.Create("dm3@ap.test", "ap_dm3", "hash", Now);
        var player = User.Create("player@ap.test", "ap_player", "hash", Now);
        db.Users.AddRange(dm, otherDm, player);

        var campaign = Campaign.Create(dm.Id, "HP Campaign", null, null, "CARO-HP000001", Now);
        var character = Character.Create(player.Id, "Cleric", "Cleric", "Dwarf", null, null, new AbilityScores(), 10, Now);
        character.AssignToCampaign(campaign.Id, Now);
        var member = campaign.AddMember(player.Id, CampaignMemberRole.Player, Now, character.Id);

        db.Campaigns.Add(campaign);
        db.Characters.Add(character);
        await db.SaveChangesAsync(_cancellationToken);

        var policy = new AccessPolicy(db);

        (await policy.CanEditCharacterHitPointsAsync(character, player.Id, _cancellationToken)).ShouldBeTrue();
        (await policy.CanEditCharacterHitPointsAsync(character, dm.Id, _cancellationToken)).ShouldBeFalse();
        (await policy.CanEditCharacterHitPointsAsync(character, otherDm.Id, _cancellationToken)).ShouldBeFalse();

        member.GrantDmStatEditPermission();
        await db.SaveChangesAsync(_cancellationToken);

        (await policy.CanEditCharacterHitPointsAsync(character, dm.Id, _cancellationToken)).ShouldBeTrue();
        (await policy.CanEditCharacterHitPointsAsync(character, otherDm.Id, _cancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public void Dm_note_visibility_never_exposes_dm_only_or_other_players_notes()
    {
        var dmId = Guid.CreateVersion7();
        var aliceId = Guid.CreateVersion7();
        var bobId = Guid.CreateVersion7();
        var outsiderId = Guid.CreateVersion7();

        var campaign = Campaign.Create(dmId, "Notes", null, null, "CARO-NT000001", Now);
        campaign.AddMember(aliceId, CampaignMemberRole.Player, Now);
        campaign.AddMember(bobId, CampaignMemberRole.Player, Now);

        var dmOnly = campaign.AddDmNote(dmId, "DM Secret", "Secret", Now);
        var forAlice = campaign.AddDmNote(dmId, "For Alice", "Note", Now);
        forAlice.ShareWithPlayer(aliceId, Now);
        var forAll = campaign.AddDmNote(dmId, "Public Info", "Info", Now);
        forAll.MakePublic(Now);

        var policy = new AccessPolicy(CreateDbContext());

        policy.CanViewDmNote(campaign, dmOnly, dmId).ShouldBeTrue();
        policy.CanViewDmNote(campaign, dmOnly, aliceId).ShouldBeFalse();
        policy.CanViewDmNote(campaign, dmOnly, outsiderId).ShouldBeFalse();

        policy.CanViewDmNote(campaign, forAlice, dmId).ShouldBeTrue();
        policy.CanViewDmNote(campaign, forAlice, aliceId).ShouldBeTrue();
        policy.CanViewDmNote(campaign, forAlice, bobId).ShouldBeFalse();

        policy.CanViewDmNote(campaign, forAll, aliceId).ShouldBeTrue();
        policy.CanViewDmNote(campaign, forAll, bobId).ShouldBeTrue();
        policy.CanViewDmNote(campaign, forAll, outsiderId).ShouldBeFalse();

        policy.CanManageCampaign(campaign, dmId).ShouldBeTrue();
        policy.CanManageCampaign(campaign, aliceId).ShouldBeFalse();
        policy.CanManageCampaign(campaign, outsiderId).ShouldBeFalse();
    }

    private ApplicationDbContext CreateDbContext()
    {
        var builder = new DbContextOptionsBuilder<ApplicationDbContext>();
        builder.UseCarotekaPostgres(Database.ConnectionString);
        return new ApplicationDbContext(builder.Options);
    }
}
