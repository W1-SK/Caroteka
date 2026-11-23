using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain;
using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Compendium;

// Decides which compendium records a user may reference from their own data (character inventory and spells,
// spellbooks): official content that the deployment serves, plus the caller's own homebrew. The SRD lock is a
// licensing rule for official content only, so it must not hide a user's own creations from them.
public sealed class CompendiumReferenceChecker(ApplicationDbContext db, IOptions<CompendiumOptions> options)
{
    public async Task EnsureReferenceableAsync<TEntry>(
        IEnumerable<Guid> ids,
        Guid callerUserId,
        string resourcePlural,
        CancellationToken cancellationToken)
        where TEntry : CompendiumEntry
    {
        var distinct = ids.Distinct().ToList();
        var found = await FindReferenceableAsync<TEntry>(distinct, callerUserId, cancellationToken);

        if (found.Count != distinct.Count)
        {
            throw new DomainException($"One or more referenced compendium {resourcePlural} do not exist or are not accessible.");
        }
    }

    public async Task<HashSet<Guid>> FindReferenceableAsync<TEntry>(
        IEnumerable<Guid> ids,
        Guid callerUserId,
        CancellationToken cancellationToken)
        where TEntry : CompendiumEntry
    {
        var distinct = ids.Distinct().ToList();
        if (distinct.Count == 0)
        {
            return [];
        }

        var found = await Referenceable<TEntry>(callerUserId)
            .AsNoTracking()
            .Where(entry => distinct.Contains(entry.Id))
            .Select(entry => entry.Id)
            .ToListAsync(cancellationToken);

        return [.. found];
    }

    // Official entries that exist but are withheld by the SRD lock. Data that already references them keeps those
    // references, so switching the lock on hides official content without destroying what users saved earlier.
    public async Task<HashSet<Guid>> FindHiddenBySrdLockAsync<TEntry>(IEnumerable<Guid> ids, CancellationToken cancellationToken)
        where TEntry : CompendiumEntry
    {
        var distinct = ids.Distinct().ToList();
        if (!options.Value.SrdOnly || distinct.Count == 0)
        {
            return [];
        }

        var found = await db.Set<TEntry>()
            .IgnoreQueryFilters([CompendiumQueryFilters.SrdOnly])
            .AsNoTracking()
            .Where(entry => entry.OwnerUserId == null && !entry.IsSrd && distinct.Contains(entry.Id))
            .Select(entry => entry.Id)
            .ToListAsync(cancellationToken);

        return [.. found];
    }

    // Only the SrdOnly filter is lifted; the Visibility filter stays as a second guard next to the explicit owner check.
    public IQueryable<TEntry> Referenceable<TEntry>(Guid callerUserId)
        where TEntry : CompendiumEntry
    {
        var srdOnly = options.Value.SrdOnly;
        return db.Set<TEntry>()
            .IgnoreQueryFilters([CompendiumQueryFilters.SrdOnly])
            .Where(entry => entry.OwnerUserId == null ? !srdOnly || entry.IsSrd : entry.OwnerUserId == callerUserId);
    }
}
