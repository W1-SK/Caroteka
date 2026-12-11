using System.Security.Cryptography;
using Caroteka.Api.Features.Characters;
using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Domain;
using Caroteka.Domain.Campaigns;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Campaigns;

public sealed class CampaignService(
    ApplicationDbContext db,
    IAccessPolicy accessPolicy,
    TimeProvider timeProvider)
{
    private const string CampaignChangedMessage = "The campaign or one of its characters was changed by another request. Try again.";

    public async Task<PagedResult<CampaignListItemDto>> ListAsync(
        Guid callerUserId,
        CampaignsQuery query,
        CancellationToken cancellationToken)
    {
        var campaigns = db.Campaigns
            .AsNoTracking()
            .Where(c => c.DungeonMasterUserId == callerUserId || c.Members.Any(m => m.UserId == callerUserId));

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = "%" + CompendiumReader.EscapeLike(query.Search.Trim()) + "%";
            campaigns = campaigns.Where(c => EF.Functions.ILike(c.Name, pattern, @"\"));
        }

        var desc = query.ResolvedSortOrder == SortOrder.Desc;
        var sorted = query.SortBy?.ToLowerInvariant() switch
        {
            "name" => (desc ? campaigns.OrderByDescending(c => c.Name) : campaigns.OrderBy(c => c.Name)).ThenBy(c => c.Id),
            "createdat" => (desc ? campaigns.OrderByDescending(c => c.CreatedAt) : campaigns.OrderBy(c => c.CreatedAt)).ThenBy(c => c.Id),
            _ => (desc || query.SortOrder is null
                ? campaigns.OrderByDescending(c => c.UpdatedAt)
                : campaigns.OrderBy(c => c.UpdatedAt)).ThenBy(c => c.Id),
        };

        var total = await sorted.CountAsync(cancellationToken);
        var rows = await sorted
            .Skip(query.Skip)
            .Take(query.ResolvedPageSize)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.DungeonMasterUserId,
                MemberCount = c.Members.Count,
                IsDm = c.DungeonMasterUserId == callerUserId,
                CallerMemberRole = c.Members
                    .Where(m => m.UserId == callerUserId)
                    .Select(m => (CampaignMemberRole?)m.MemberRole)
                    .FirstOrDefault(),
                c.IsActive,
                c.UpdatedAt,
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new CampaignListItemDto
            {
                Id = r.Id,
                Name = r.Name,
                DungeonMasterUserId = r.DungeonMasterUserId,
                MemberCount = r.MemberCount,
                CallerRole = r.IsDm
                    ? nameof(CampaignMemberRole.DungeonMaster)
                    : r.CallerMemberRole?.ToString() ?? nameof(CampaignMemberRole.Player),
                IsActive = r.IsActive,
                UpdatedAt = r.UpdatedAt,
            })
            .ToList();

        return PagedResult.Create(items, query, total);
    }

    public async Task<CampaignDetailDto> GetByIdAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .AsNoTracking()
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanViewCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        var isDm = accessPolicy.CanManageCampaign(campaign, callerUserId);
        return await MapToDetailDtoAsync(campaign, isDm, cancellationToken);
    }

    public async Task<IReadOnlyList<CharacterListItemDto>> GetPlayerCharactersAsync(
        Guid campaignId,
        Guid callerUserId,
        CancellationToken cancellationToken)
    {
        if (!await accessPolicy.CanManageCampaignAsync(campaignId, callerUserId, cancellationToken))
        {
            throw NotFoundException.For("Campaign");
        }

        return await db.Characters
            .AsNoTracking()
            .Where(c => c.CampaignId == campaignId)
            .OrderBy(c => c.Name)
            .Select(c => new CharacterListItemDto
            {
                Id = c.Id,
                Name = c.Name,
                ClassName = c.ClassName,
                RaceName = c.RaceName,
                Level = c.Level,
                CurrentHitPoints = c.CurrentHitPoints,
                MaxHitPoints = c.MaxHitPoints,
                CampaignId = c.CampaignId,
                IsPublic = c.IsPublic,
                UpdatedAt = c.UpdatedAt,
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<CampaignDetailDto> CreateAsync(
        Guid callerUserId,
        CreateCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var inviteCode = await GenerateUniqueInviteCodeAsync(cancellationToken);
        var campaign = Campaign.Create(
            callerUserId,
            request.Name,
            request.Description,
            request.Setting,
            inviteCode,
            timeProvider.GetUtcNow());

        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync(cancellationToken);

        return await MapToDetailDtoAsync(campaign, includeInviteCode: true, cancellationToken);
    }

    public async Task<CampaignDetailDto> UpdateAsync(
        Guid id,
        Guid callerUserId,
        UpdateCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanManageCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        campaign.UpdateDetails(request.Name, request.Description, request.IsActive, timeProvider.GetUtcNow(), request.Setting);
        await db.SaveChangesAsync(cancellationToken);

        return await MapToDetailDtoAsync(campaign, includeInviteCode: true, cancellationToken);
    }

    // Detaching characters races character edits and joins (xmin conflicts); re-reading and detaching again is safe.
    public Task DeleteAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken) =>
        WriteRaces.RetryOnceOnConflictAsync(
            db,
            ct => DeleteOnceAsync(id, callerUserId, ct),
            CampaignChangedMessage,
            "The campaign no longer exists.",
            cancellationToken);

    private async Task DeleteOnceAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanManageCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        var now = timeProvider.GetUtcNow();
        var characters = await db.Characters
            .Where(c => c.CampaignId == id)
            .ToListAsync(cancellationToken);

        foreach (var character in characters)
        {
            character.RemoveFromCampaign(now);
        }

        db.Campaigns.Remove(campaign);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CampaignInvitePreviewDto> GetInvitePreviewAsync(string code, CancellationToken cancellationToken)
    {
        var normalizedCode = code.Trim();
        if (string.IsNullOrWhiteSpace(normalizedCode) || normalizedCode.Length > Campaign.InviteCodeMaxLength)
        {
            throw NotFoundException.For("Campaign invite");
        }

        var campaign = await db.Campaigns
            .AsNoTracking()
            .Where(c => c.InviteCode == normalizedCode && c.IsActive)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Description,
                c.Setting,
                c.DungeonMasterUserId,
                MemberCount = c.Members.Count,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For("Campaign invite");

        var dmName = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == campaign.DungeonMasterUserId)
            .Select(u => u.UserName)
            .FirstOrDefaultAsync(cancellationToken);

        return new CampaignInvitePreviewDto
        {
            CampaignId = campaign.Id,
            Name = campaign.Name,
            Description = campaign.Description,
            Setting = campaign.Setting,
            DungeonMasterName = dmName ?? "Dungeon Master",
            MemberCount = campaign.MemberCount,
        };
    }

    // Two joins can link one character into two campaigns, or add the same user twice; the unique indexes and the
    // xmin tokens on characters and members reject the second write, and the retry re-runs the checks against it.
    public Task<CampaignDetailDto> JoinAsync(
        Guid callerUserId,
        JoinCampaignRequest request,
        CancellationToken cancellationToken) =>
        WriteRaces.RetryOnceOnConflictAsync(
            db,
            ct => JoinOnceAsync(callerUserId, request, ct),
            "The campaign membership was changed by another request. Try again.",
            "The campaign or character no longer exists.",
            cancellationToken);

    private async Task<CampaignDetailDto> JoinOnceAsync(
        Guid callerUserId,
        JoinCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var code = request.InviteCode.Trim();
        var campaign = await db.Campaigns
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.InviteCode == code && c.IsActive, cancellationToken)
            ?? throw NotFoundException.For("Campaign invite");

        var now = timeProvider.GetUtcNow();

        Domain.Characters.Character? character = null;
        if (request.CharacterId is { } characterId)
        {
            character = await db.Characters
                .FirstOrDefaultAsync(c => c.Id == characterId && c.OwnerUserId == callerUserId, cancellationToken)
                ?? throw NotFoundException.For("Character");

            if (character.CampaignId is { } assignedCampaignId && assignedCampaignId != campaign.Id)
            {
                throw new ConflictException("Character is already assigned to another campaign.");
            }
        }

        var existingMember = campaign.FindMember(callerUserId);
        if (existingMember is null)
        {
            var added = campaign.AddMember(callerUserId, CampaignMemberRole.Player, now, request.CharacterId);
            db.CampaignMembers.Add(added);
            character?.AssignToCampaign(campaign.Id, now);
        }
        else if (character is not null)
        {
            if (existingMember.MemberRole != CampaignMemberRole.Player)
            {
                throw new DomainException("Only players can assign a character when joining a campaign.");
            }

            if (existingMember.CharacterId is { } previousCharacterId && previousCharacterId != character.Id)
            {
                var previous = await db.Characters
                    .FirstOrDefaultAsync(c => c.Id == previousCharacterId, cancellationToken);
                previous?.RemoveFromCampaign(now);
            }

            existingMember.AssignCharacter(character.Id);
            character.AssignToCampaign(campaign.Id, now);
        }

        await db.SaveChangesAsync(cancellationToken);

        var isDm = accessPolicy.CanManageCampaign(campaign, callerUserId);
        return await MapToDetailDtoAsync(campaign, isDm, cancellationToken);
    }

    public async Task<IReadOnlyList<CampaignMemberDto>> GetMembersAsync(
        Guid campaignId,
        Guid callerUserId,
        CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .AsNoTracking()
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanViewCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        return await MapMembersAsync(campaign.Members, cancellationToken);
    }

    // Only the member can change their own consent, so the DM can never grant themselves edit rights.
    public async Task<CampaignMemberDto> SetDmStatEditsAsync(
        Guid campaignId,
        Guid callerUserId,
        bool allowsDmStatEdits,
        CancellationToken cancellationToken)
    {
        var member = await db.CampaignMembers
            .FirstOrDefaultAsync(m => m.CampaignId == campaignId && m.UserId == callerUserId, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (allowsDmStatEdits)
        {
            member.GrantDmStatEditPermission();
        }
        else
        {
            member.RevokeDmStatEditPermission();
        }

        await WriteRaces.SaveChangesAsync(db, CampaignChangedMessage, "The campaign member no longer exists.", cancellationToken);

        return (await MapMembersAsync([member], cancellationToken)).Single();
    }

    public async Task<RegenerateInviteResponse> RegenerateInviteCodeAsync(
        Guid campaignId,
        Guid callerUserId,
        CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanManageCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        var newCode = await GenerateUniqueInviteCodeAsync(cancellationToken);
        campaign.RegenerateInviteCode(newCode, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);

        return new RegenerateInviteResponse(newCode);
    }

    // Same as DeleteAsync: a parallel join or character edit only changes which rows have to be unlinked.
    public Task RemoveMemberAsync(
        Guid campaignId,
        Guid targetUserId,
        Guid callerUserId,
        CancellationToken cancellationToken) =>
        WriteRaces.RetryOnceOnConflictAsync(
            db,
            ct => RemoveMemberOnceAsync(campaignId, targetUserId, callerUserId, ct),
            CampaignChangedMessage,
            "The campaign member no longer exists.",
            cancellationToken);

    private async Task RemoveMemberOnceAsync(
        Guid campaignId,
        Guid targetUserId,
        Guid callerUserId,
        CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw NotFoundException.For("Campaign");

        if (!accessPolicy.CanViewCampaign(campaign, callerUserId))
        {
            throw NotFoundException.For("Campaign");
        }

        var isDm = accessPolicy.CanManageCampaign(campaign, callerUserId);
        if (!isDm && callerUserId != targetUserId)
        {
            throw new ForbiddenException("Only the campaign Dungeon Master can remove another member.");
        }

        var member = campaign.FindMember(targetUserId)
            ?? throw NotFoundException.For("Campaign member");

        campaign.RemoveMember(targetUserId);
        db.CampaignMembers.Remove(member);

        var now = timeProvider.GetUtcNow();
        var linkedCharacters = await db.Characters
            .Where(c => c.CampaignId == campaignId && (c.OwnerUserId == targetUserId || c.Id == member.CharacterId))
            .ToListAsync(cancellationToken);

        foreach (var character in linkedCharacters)
        {
            character.RemoveFromCampaign(now);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> GenerateUniqueInviteCodeAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = "CARO-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
            var exists = await db.Campaigns
                .AsNoTracking()
                .AnyAsync(c => c.InviteCode == code, cancellationToken);
            if (!exists)
            {
                return code;
            }
        }
    }

    private async Task<CampaignDetailDto> MapToDetailDtoAsync(
        Campaign campaign,
        bool includeInviteCode,
        CancellationToken cancellationToken)
    {
        var members = await MapMembersAsync(campaign.Members, cancellationToken);
        var dmName = members.FirstOrDefault(m => m.UserId == campaign.DungeonMasterUserId)?.UserName
            ?? await db.Users.AsNoTracking()
                .Where(u => u.Id == campaign.DungeonMasterUserId)
                .Select(u => u.UserName)
                .FirstOrDefaultAsync(cancellationToken)
            ?? "Dungeon Master";

        return new CampaignDetailDto
        {
            Id = campaign.Id,
            Name = campaign.Name,
            Description = campaign.Description,
            Setting = campaign.Setting,
            DungeonMasterUserId = campaign.DungeonMasterUserId,
            DungeonMasterName = dmName,
            InviteCode = includeInviteCode ? campaign.InviteCode : null,
            IsActive = campaign.IsActive,
            Members = members,
            Quests = [], // TODO: populate quests in B4
            SessionLogs = [], // TODO: populate session logs in B4
            CreatedAt = campaign.CreatedAt,
            UpdatedAt = campaign.UpdatedAt,
        };
    }

    private async Task<IReadOnlyList<CampaignMemberDto>> MapMembersAsync(
        IReadOnlyCollection<CampaignMember> members,
        CancellationToken cancellationToken)
    {
        if (members.Count == 0)
        {
            return [];
        }

        var userIds = members.Select(m => m.UserId).Distinct().ToList();
        var userNames = await db.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UserName })
            .ToDictionaryAsync(u => u.Id, u => u.UserName, cancellationToken);

        var characterIds = members
            .Where(m => m.CharacterId.HasValue)
            .Select(m => m.CharacterId!.Value)
            .Distinct()
            .ToList();

        var characterNames = characterIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Characters
                .AsNoTracking()
                .Where(c => characterIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name })
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        return members
            .OrderBy(m => m.JoinedAt)
            .Select(m => new CampaignMemberDto
            {
                UserId = m.UserId,
                UserName = userNames.GetValueOrDefault(m.UserId, "Unknown"),
                MemberRole = m.MemberRole.ToString(),
                CharacterId = m.CharacterId,
                CharacterName = m.CharacterId is { } cid ? characterNames.GetValueOrDefault(cid) : null,
                AllowsDmStatEdits = m.AllowsDmStatEdits,
                JoinedAt = m.JoinedAt,
            })
            .ToList();
    }
}
