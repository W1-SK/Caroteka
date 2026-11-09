using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Domain;
using Caroteka.Domain.Characters;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Characters;

public sealed class CharacterService(
    ApplicationDbContext db,
    IAccessPolicy accessPolicy,
    TimeProvider timeProvider)
{
    public async Task<PagedResult<CharacterListItemDto>> ListAsync(
        Guid callerUserId,
        CharactersQuery query,
        CancellationToken cancellationToken)
    {
        var characters = db.Characters
            .AsNoTracking()
            .Where(c => c.OwnerUserId == callerUserId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = "%" + CompendiumReader.EscapeLike(query.Search.Trim()) + "%";
            characters = characters.Where(c =>
                EF.Functions.ILike(c.Name, pattern, @"\")
                || EF.Functions.ILike(c.ClassName, pattern, @"\")
                || EF.Functions.ILike(c.RaceName, pattern, @"\"));
        }

        var desc = query.ResolvedSortOrder == SortOrder.Desc;
        var sorted = query.SortBy?.ToLowerInvariant() switch
        {
            "name" => (desc ? characters.OrderByDescending(c => c.Name) : characters.OrderBy(c => c.Name)).ThenBy(c => c.Id),
            "level" => (desc ? characters.OrderByDescending(c => c.Level) : characters.OrderBy(c => c.Level)).ThenBy(c => c.Id),
            "createdat" => (desc ? characters.OrderByDescending(c => c.CreatedAt) : characters.OrderBy(c => c.CreatedAt)).ThenBy(c => c.Id),
            _ => (desc || query.SortOrder is null
                ? characters.OrderByDescending(c => c.UpdatedAt)
                : characters.OrderBy(c => c.UpdatedAt)).ThenBy(c => c.Id),
        };

        var total = await sorted.CountAsync(cancellationToken);
        var items = await sorted
            .Skip(query.Skip)
            .Take(query.ResolvedPageSize)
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

        return PagedResult.Create(items, query, total);
    }

    public async Task<CharacterDetailDto> GetByIdAsync(Guid id, Guid? callerUserId, CancellationToken cancellationToken)
    {
        var character = await db.Characters
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw NotFoundException.For("Character");

        Guid? dmUserId = null;
        if (!character.IsPublic
            && callerUserId is { } uid
            && character.OwnerUserId != uid
            && character.CampaignId is { } campaignId)
        {
            dmUserId = await db.Campaigns
                .AsNoTracking()
                .Where(c => c.Id == campaignId)
                .Select(c => (Guid?)c.DungeonMasterUserId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (!accessPolicy.CanViewCharacter(character, callerUserId, dmUserId))
        {
            throw NotFoundException.For("Character");
        }

        return CharacterMapping.ToDetailDto(character);
    }

    public async Task<CharacterDetailDto> CreateAsync(
        Guid callerUserId,
        CreateCharacterRequest request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var abilityScores = new AbilityScores(
            request.AbilityScores.Strength,
            request.AbilityScores.Dexterity,
            request.AbilityScores.Constitution,
            request.AbilityScores.Intelligence,
            request.AbilityScores.Wisdom,
            request.AbilityScores.Charisma);

        var character = Character.Create(
            callerUserId,
            request.Name,
            request.ClassName,
            request.RaceName,
            request.Background,
            request.Alignment,
            abilityScores,
            request.MaxHitPoints,
            now,
            request.Subclass,
            request.SubraceName);

        if (request.CampaignId is { } campaignId)
        {
            // One message for missing, inactive and foreign campaigns, so the response does not reveal which ids exist.
            var member = await db.CampaignMembers
                .FirstOrDefaultAsync(
                    m => m.CampaignId == campaignId
                        && m.UserId == callerUserId
                        && db.Campaigns.Any(c => c.Id == campaignId && c.IsActive),
                    cancellationToken)
                ?? throw new DomainException("Characters can only be assigned to an active campaign you belong to.");

            if (member.MemberRole != Domain.Campaigns.CampaignMemberRole.Player)
            {
                throw new DomainException("Only campaign players can link a character to a campaign.");
            }

            if (member.CharacterId is not null)
            {
                throw new ConflictException("You already have a character assigned to this campaign.");
            }

            character.AssignToCampaign(campaignId, now);
            member.AssignCharacter(character.Id);
        }

        db.Characters.Add(character);
        await db.SaveChangesAsync(cancellationToken);

        return CharacterMapping.ToDetailDto(character);
    }

    public async Task<CharacterDetailDto> UpdateProfileAsync(
        Guid id,
        Guid callerUserId,
        UpdateCharacterProfileRequest request,
        CancellationToken cancellationToken)
    {
        var character = await GetOwnedCharacterAsync(id, callerUserId, cancellationToken);
        var now = timeProvider.GetUtcNow();

        await ValidateCompendiumItemReferencesAsync(request.Inventory, cancellationToken);
        await ValidateCompendiumSpellReferencesAsync(request.Spellbook, cancellationToken);

        character.UpdateIdentity(
            request.Name,
            request.Background,
            request.Alignment,
            now,
            request.Subclass,
            request.SubraceName);
        character.SetVisibility(request.IsPublic, now);
        character.ReplaceSheetData(CharacterMapping.ToSheetDomain(request.SheetData), now);
        character.ReplaceInventory(CharacterMapping.ToInventoryDomain(request.Inventory), now);
        character.ReplaceSpellbook(CharacterMapping.ToSpellbookDomain(request.Spellbook, now), now);

        await db.SaveChangesAsync(cancellationToken);
        return CharacterMapping.ToDetailDto(character);
    }

    public async Task<CharacterDetailDto> LevelUpAsync(
        Guid id,
        Guid callerUserId,
        LevelUpCharacterRequest request,
        CancellationToken cancellationToken)
    {
        var character = await GetOwnedCharacterAsync(id, callerUserId, cancellationToken);
        character.LevelUp(request.AdditionalHitPoints, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return CharacterMapping.ToDetailDto(character);
    }

    public async Task<CharacterDetailDto> UpdateMechanicsAsync(
        Guid id,
        Guid callerUserId,
        UpdateCharacterMechanicsRequest request,
        CancellationToken cancellationToken)
    {
        var character = await GetOwnedCharacterAsync(id, callerUserId, cancellationToken);
        character.UpdateMechanics(
            request.ExperiencePoints,
            request.ArmorClass,
            request.Initiative,
            request.Speed,
            request.HitDice,
            request.HitDiceUsed,
            timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return CharacterMapping.ToDetailDto(character);
    }

    public async Task<CharacterDetailDto> UpdateAbilityScoresAsync(
        Guid id,
        Guid callerUserId,
        AbilityScoresDto request,
        CancellationToken cancellationToken)
    {
        var character = await GetOwnedCharacterAsync(id, callerUserId, cancellationToken);
        character.SetAbilityScores(
            request.Strength,
            request.Dexterity,
            request.Constitution,
            request.Intelligence,
            request.Wisdom,
            request.Charisma,
            timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return CharacterMapping.ToDetailDto(character);
    }

    public async Task<CharacterDetailDto> UpdateInventoryAsync(
        Guid id,
        Guid callerUserId,
        InventoryDataDto request,
        CancellationToken cancellationToken)
    {
        var character = await GetOwnedCharacterAsync(id, callerUserId, cancellationToken);
        await ValidateCompendiumItemReferencesAsync(request, cancellationToken);

        character.ReplaceInventory(CharacterMapping.ToInventoryDomain(request), timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return CharacterMapping.ToDetailDto(character);
    }

    public async Task<CharacterDetailDto> UpdateSpellbookAsync(
        Guid id,
        Guid callerUserId,
        SpellbookDataDto request,
        CancellationToken cancellationToken)
    {
        var character = await GetOwnedCharacterAsync(id, callerUserId, cancellationToken);
        await ValidateCompendiumSpellReferencesAsync(request, cancellationToken);

        var now = timeProvider.GetUtcNow();
        character.ReplaceSpellbook(CharacterMapping.ToSpellbookDomain(request, now), now);
        await db.SaveChangesAsync(cancellationToken);
        return CharacterMapping.ToDetailDto(character);
    }

    public async Task<CharacterDetailDto> UpdateHitPointsAsync(
        Guid id,
        Guid callerUserId,
        UpdateHitPointsRequest request,
        CancellationToken cancellationToken)
    {
        var character = await db.Characters
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw NotFoundException.For("Character");

        if (!await accessPolicy.CanEditCharacterHitPointsAsync(character, callerUserId, cancellationToken))
        {
            throw NotFoundException.For("Character");
        }

        character.UpdateHitPoints(
            request.CurrentHitPoints,
            request.TemporaryHitPoints,
            request.DeathSaves?.Successes,
            request.DeathSaves?.Failures,
            timeProvider.GetUtcNow());

        await db.SaveChangesAsync(cancellationToken);
        return CharacterMapping.ToDetailDto(character);
    }

    public async Task DeleteAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken)
    {
        var character = await GetOwnedCharacterAsync(id, callerUserId, cancellationToken);
        db.Characters.Remove(character);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Character> GetOwnedCharacterAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken)
    {
        var character = await db.Characters
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw NotFoundException.For("Character");

        if (!accessPolicy.CanManageCharacter(character, callerUserId))
        {
            throw NotFoundException.For("Character");
        }

        return character;
    }

    // Relies on ApplicationDbContext global query filters (SrdOnly + Visibility) so non-SRD
    // or private foreign homebrew entries are rejected as invalid references.
    private async Task ValidateCompendiumItemReferencesAsync(InventoryDataDto inventory, CancellationToken cancellationToken)
    {
        var itemIds = inventory.Items
            .Where(i => i.CompendiumItemId.HasValue)
            .Select(i => i.CompendiumItemId!.Value)
            .Distinct()
            .ToList();

        if (itemIds.Count == 0)
        {
            return;
        }

        var existingCount = await db.Items
            .AsNoTracking()
            .CountAsync(i => itemIds.Contains(i.Id), cancellationToken);

        if (existingCount != itemIds.Count)
        {
            throw new DomainException("One or more referenced compendium items do not exist or are not accessible.");
        }
    }

    private async Task ValidateCompendiumSpellReferencesAsync(SpellbookDataDto spellbook, CancellationToken cancellationToken)
    {
        var spellIds = spellbook.Spells
            .Where(s => s.CompendiumSpellId.HasValue)
            .Select(s => s.CompendiumSpellId!.Value)
            .Distinct()
            .ToList();

        if (spellIds.Count == 0)
        {
            return;
        }

        var existingCount = await db.Spells
            .AsNoTracking()
            .CountAsync(s => spellIds.Contains(s.Id), cancellationToken);

        if (existingCount != spellIds.Count)
        {
            throw new DomainException("One or more referenced compendium spells do not exist or are not accessible.");
        }
    }
}
