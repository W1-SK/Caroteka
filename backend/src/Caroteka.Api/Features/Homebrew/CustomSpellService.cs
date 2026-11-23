using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain;
using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Homebrew;

public sealed class CustomSpellService(
    ApplicationDbContext db,
    IOptions<CompendiumOptions> options,
    TimeProvider timeProvider)
{
    private const string Resource = "Custom spell";
    private const string ConflictMessage = "The custom spell was changed or deleted by another request; reload it and try again.";
    private const string MissingReferenceMessage = "The request references data that no longer exists.";

    public Task<List<CustomSpellDto>> ListAsync(Guid callerUserId, CancellationToken cancellationToken) =>
        Owned(callerUserId)
            .AsNoTracking()
            .OrderBy(spell => spell.Name)
            .ThenBy(spell => spell.Id)
            .Take(Spell.MaxCustomSpellsPerUser)
            .Select(CustomSpellDto.Projection)
            .ToListAsync(cancellationToken);

    public async Task<CustomSpellDto> GetAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken) =>
        await Owned(callerUserId)
            .AsNoTracking()
            .Where(spell => spell.Id == id)
            .Select(CustomSpellDto.Projection)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For(Resource);

    // TODO: serialize concurrent creates per user if the cap ever needs to be exact; parallel requests can overshoot it slightly.
    public async Task<CustomSpellDto> CreateAsync(Guid callerUserId, SaveCustomSpellRequest request, CancellationToken cancellationToken)
    {
        if (await Owned(callerUserId).CountAsync(cancellationToken) >= Spell.MaxCustomSpellsPerUser)
        {
            throw new DomainException($"You can have at most {Spell.MaxCustomSpellsPerUser} custom spells.");
        }

        var spell = Spell.CreateCustom(
            Guid.CreateVersion7(),
            callerUserId,
            options.Value.DefaultLanguage,
            request.ToContent(),
            timeProvider.GetUtcNow());

        db.Spells.Add(spell);
        await WriteRaces.SaveChangesAsync(db, ConflictMessage, MissingReferenceMessage, cancellationToken);
        return CustomSpellDto.FromSpell(spell);
    }

    public async Task<CustomSpellDto> UpdateAsync(
        Guid id,
        Guid callerUserId,
        SaveCustomSpellRequest request,
        CancellationToken cancellationToken)
    {
        var spell = await FindOwnedAsync(id, callerUserId, cancellationToken);
        spell.UpdateCustom(request.ToContent(), timeProvider.GetUtcNow());
        await WriteRaces.SaveChangesAsync(db, ConflictMessage, MissingReferenceMessage, cancellationToken);
        return CustomSpellDto.FromSpell(spell);
    }

    // Character sheets keep their compendiumSpellId copies: they hold the spell's name and level themselves,
    // so the entry stays readable, and rewriting other aggregates here would be a hidden side effect.
    public async Task DeleteAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken)
    {
        var spell = await FindOwnedAsync(id, callerUserId, cancellationToken);
        db.Spells.Remove(spell);
        await WriteRaces.SaveChangesAsync(db, ConflictMessage, MissingReferenceMessage, cancellationToken);
    }

    private async Task<Spell> FindOwnedAsync(Guid id, Guid callerUserId, CancellationToken cancellationToken) =>
        await Owned(callerUserId).SingleOrDefaultAsync(spell => spell.Id == id, cancellationToken)
            ?? throw NotFoundException.For(Resource);

    // The SRD lock restricts official content only, so it is lifted here; ownership is the filter that matters.
    // A foreign or missing id both end up as 404, so the endpoint never reveals that another user's spell exists.
    private IQueryable<Spell> Owned(Guid callerUserId) =>
        db.Spells
            .IgnoreQueryFilters([CompendiumQueryFilters.SrdOnly])
            .Where(spell => spell.OwnerUserId == callerUserId && spell.ContentOrigin == ContentOrigin.Homebrew);
}
