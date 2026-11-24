using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain;
using Caroteka.Domain.Compendium;
using Caroteka.Domain.Spellbooks;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Spellbooks;

public sealed class SpellbookService(
    ApplicationDbContext db,
    CompendiumReferenceChecker compendiumReferences,
    TimeProvider timeProvider)
{
    private const string Resource = "Spellbook";
    private const string ConflictMessage = "The spellbook was changed or deleted by another request; reload it and try again.";
    private const string MissingReferenceMessage = "A referenced spell or character no longer exists.";

    public Task<List<SpellbookDto>> ListAsync(Guid callerUserId, CancellationToken cancellationToken) =>
        Project(Owned(callerUserId).OrderByDescending(book => book.UpdatedAt).ThenByDescending(book => book.Id), callerUserId)
            .Take(Spellbook.MaxSpellbooksPerUser)
            .ToListAsync(cancellationToken);

    public async Task<SpellbookDto> GetAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken) =>
        await Project(Owned(callerUserId).Where(book => book.Id == id), callerUserId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For(Resource);

    // TODO: serialize concurrent creates per user if the cap ever needs to be exact; parallel requests can overshoot it slightly.
    public async Task<SpellbookDto> CreateAsync(Guid callerUserId, SaveSpellbookRequest request, CancellationToken cancellationToken)
    {
        if (await Owned(callerUserId).CountAsync(cancellationToken) >= Spellbook.MaxSpellbooksPerUser)
        {
            throw new DomainException($"You can have at most {Spellbook.MaxSpellbooksPerUser} spellbooks.");
        }

        var spellIds = await EnsureReferencesAsync(callerUserId, request, cancellationToken);
        var spellbook = Spellbook.Create(callerUserId, request.Title, request.CharacterId, spellIds, timeProvider.GetUtcNow());

        db.Spellbooks.Add(spellbook);
        await WriteRaces.SaveChangesAsync(db, ConflictMessage, MissingReferenceMessage, cancellationToken);
        return await GetAsync(spellbook.Id, callerUserId, cancellationToken);
    }

    public async Task<SpellbookDto> UpdateAsync(
        Guid id,
        Guid callerUserId,
        SaveSpellbookRequest request,
        CancellationToken cancellationToken)
    {
        var spellbook = await Owned(callerUserId)
            .Include(book => book.Spells)
            .SingleOrDefaultAsync(book => book.Id == id, cancellationToken)
            ?? throw NotFoundException.For(Resource);

        var spellIds = await EnsureReferencesAsync(callerUserId, request, cancellationToken);
        spellIds.AddRange(await HiddenEntriesToKeepAsync(spellbook, spellIds, cancellationToken));
        spellbook.Update(request.Title, request.CharacterId, spellIds, timeProvider.GetUtcNow());

        await WriteRaces.SaveChangesAsync(db, ConflictMessage, MissingReferenceMessage, cancellationToken);
        return await GetAsync(spellbook.Id, callerUserId, cancellationToken);
    }

    // Custom spells in the book are separate rows owned by the user and are left untouched.
    public async Task DeleteAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken)
    {
        var deleted = await Owned(callerUserId).Where(book => book.Id == id).ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
        {
            throw NotFoundException.For(Resource);
        }
    }

    // The client never sees official spells hidden by the SRD lock, so it cannot send them back; a PUT keeps them
    // after the requested list in their stored order instead of deleting them. They count toward MaxSpells.
    private async Task<IEnumerable<Guid>> HiddenEntriesToKeepAsync(
        Spellbook spellbook,
        IReadOnlyCollection<Guid> requestedSpellIds,
        CancellationToken cancellationToken)
    {
        var stored = spellbook.Spells.OrderBy(entry => entry.Position).Select(entry => entry.SpellId).ToList();
        var hidden = await compendiumReferences.FindHiddenBySrdLockAsync<Spell>(stored, cancellationToken);
        return stored.Where(spellId => hidden.Contains(spellId) && !requestedSpellIds.Contains(spellId));
    }

    private IQueryable<Spellbook> Owned(Guid callerUserId) =>
        db.Spellbooks.Where(book => book.OwnerUserId == callerUserId);

    // The joined spells use the same rule as writes: official spells allowed by the current SRD lock plus the
    // caller's own homebrew. An official spell saved before the lock was switched on drops out of the response
    // instead of leaking non-SRD content; the stored entry survives updates and reappears if the lock is lifted.
    private IQueryable<SpellbookDto> Project(IQueryable<Spellbook> books, Guid callerUserId)
    {
        var spells = compendiumReferences.Referenceable<Spell>(callerUserId);
        var characters = db.Characters;

        return books
            .AsNoTracking()
            .Select(book => new SpellbookDto
            {
                Id = book.Id,
                Title = book.Title,
                CharacterId = book.CharacterId,
                CharacterName = characters
                    .Where(character => character.Id == book.CharacterId && character.OwnerUserId == book.OwnerUserId)
                    .Select(character => character.Name)
                    .FirstOrDefault(),
                Spells = (
                    from entry in book.Spells
                    join spell in spells on entry.SpellId equals spell.Id
                    orderby entry.Position
                    select new SpellbookSpellDto
                    {
                        SpellId = spell.Id,
                        IsCustom = spell.ContentOrigin == ContentOrigin.Homebrew,
                        Name = spell.Name,
                        Level = spell.Level,
                        School = spell.School,
                    }).ToList(),
                UpdatedAt = book.UpdatedAt,
            });
    }

    // Both checks answer with the same message whether the target is missing or belongs to someone else,
    // so the endpoint cannot be used to probe for other users' characters or custom spells.
    private async Task<List<Guid>> EnsureReferencesAsync(
        Guid callerUserId,
        SaveSpellbookRequest request,
        CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();

        if (request.CharacterId is { } characterId
            && !await db.Characters.AnyAsync(c => c.Id == characterId && c.OwnerUserId == callerUserId, cancellationToken))
        {
            failures.Add(new ValidationFailure(nameof(SaveSpellbookRequest.CharacterId), "The character does not exist or is not yours."));
        }

        var spellIds = request.Spells.Select(spell => spell.SpellId).ToList();
        var referenceable = await compendiumReferences.FindReferenceableAsync<Spell>(spellIds, callerUserId, cancellationToken);
        for (var index = 0; index < spellIds.Count; index++)
        {
            if (!referenceable.Contains(spellIds[index]))
            {
                failures.Add(new ValidationFailure(
                    $"{nameof(SaveSpellbookRequest.Spells)}[{index}].{nameof(SpellbookSpellReference.SpellId)}",
                    "The spell does not exist or is not accessible."));
            }
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        return spellIds;
    }
}
