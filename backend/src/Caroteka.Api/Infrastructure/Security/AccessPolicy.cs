using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Characters;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Infrastructure.Security;

internal sealed class AccessPolicy(ApplicationDbContext db) : IAccessPolicy
{
    public async Task<bool> CanViewCharacterAsync(Guid characterId, Guid? callerUserId, CancellationToken cancellationToken = default)
    {
        var row = await db.Characters
            .AsNoTracking()
            .Where(c => c.Id == characterId)
            .Select(c => new { c.OwnerUserId, c.IsPublic, c.CampaignId })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return false;
        }

        if (row.IsPublic || (callerUserId is { } uid && row.OwnerUserId == uid))
        {
            return true;
        }

        if (callerUserId is null || row.CampaignId is null)
        {
            return false;
        }

        return await db.Campaigns
            .AsNoTracking()
            .AnyAsync(c => c.Id == row.CampaignId.Value && c.DungeonMasterUserId == callerUserId.Value, cancellationToken);
    }

    public bool CanViewCharacter(Character character, Guid? callerUserId, Guid? campaignDungeonMasterUserId)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.IsPublic)
        {
            return true;
        }

        if (callerUserId is not { } uid || uid == Guid.Empty)
        {
            return false;
        }

        return character.OwnerUserId == uid
            || (character.CampaignId is not null && campaignDungeonMasterUserId == uid);
    }

    public bool CanManageCharacter(Character character, Guid callerUserId)
    {
        ArgumentNullException.ThrowIfNull(character);
        return callerUserId != Guid.Empty && character.OwnerUserId == callerUserId;
    }

    public async Task<bool> CanEditCharacterHitPointsAsync(Character character, Guid callerUserId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (callerUserId == Guid.Empty)
        {
            return false;
        }

        if (character.OwnerUserId == callerUserId)
        {
            return true;
        }

        if (character.CampaignId is not { } campaignId)
        {
            return false;
        }

        var campaign = await db.Campaigns
            .AsNoTracking()
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken);

        return campaign is not null && campaign.CanDungeonMasterEditStats(callerUserId, character.OwnerUserId);
    }

    public bool CanViewCampaign(Campaign campaign, Guid callerUserId)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        return callerUserId != Guid.Empty
            && (campaign.DungeonMasterUserId == callerUserId || campaign.FindMember(callerUserId) is not null);
    }

    public bool CanManageCampaign(Campaign campaign, Guid callerUserId)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        return callerUserId != Guid.Empty && campaign.DungeonMasterUserId == callerUserId;
    }

    public bool CanViewDmNote(Campaign campaign, DmNote note, Guid callerUserId)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(note);

        if (note.CampaignId != campaign.Id || !CanViewCampaign(campaign, callerUserId))
        {
            return false;
        }

        if (campaign.DungeonMasterUserId == callerUserId)
        {
            return true;
        }

        return note.Visibility switch
        {
            NoteVisibility.Public => true,
            NoteVisibility.SharedWithPlayer => note.RelatedUserId == callerUserId,
            _ => false,
        };
    }

    public async Task<bool> CanManageCampaignAsync(Guid campaignId, Guid callerUserId, CancellationToken cancellationToken = default)
    {
        if (callerUserId == Guid.Empty)
        {
            return false;
        }

        return await db.Campaigns
            .AsNoTracking()
            .AnyAsync(c => c.Id == campaignId && c.DungeonMasterUserId == callerUserId, cancellationToken);
    }
}
