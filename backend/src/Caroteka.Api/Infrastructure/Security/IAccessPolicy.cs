using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Characters;

namespace Caroteka.Api.Infrastructure.Security;

public interface IAccessPolicy
{
    Task<bool> CanViewCharacterAsync(Guid characterId, Guid? callerUserId, CancellationToken cancellationToken = default);

    bool CanViewCharacter(Character character, Guid? callerUserId, Guid? campaignDungeonMasterUserId);

    bool CanManageCharacter(Character character, Guid callerUserId);

    Task<bool> CanEditCharacterHitPointsAsync(Character character, Guid callerUserId, CancellationToken cancellationToken = default);

    bool CanViewCampaign(Campaign campaign, Guid callerUserId);

    bool CanManageCampaign(Campaign campaign, Guid callerUserId);

    bool CanViewDmNote(Campaign campaign, DmNote note, Guid callerUserId);

    Task<bool> CanManageCampaignAsync(Guid campaignId, Guid callerUserId, CancellationToken cancellationToken = default);
}
