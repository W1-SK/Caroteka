using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.Mapping;
using Caroteka.Importer.Reporting;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Importer.Persistence;

// Idempotent upsert by deterministic id: existing official records are updated through their domain
// methods, new ones are added, records that disappeared from the source are only reported.
internal sealed class CompendiumUpserter(ApplicationDbContext db, ImportReport report, IReadOnlyDictionary<Guid, string?> descriptions)
{
    private const int BatchSize = 500;

    public Task UpsertAsync(CompendiumCategory category, IReadOnlyList<ICompendiumRow> rows, CancellationToken cancellationToken) =>
        category switch
        {
            CompendiumCategory.Spell => UpsertAsync<Spell>(category, rows, cancellationToken),
            CompendiumCategory.Monster => UpsertAsync<Monster>(category, rows, cancellationToken),
            CompendiumCategory.Item => UpsertAsync<Item>(category, rows, cancellationToken),
            CompendiumCategory.Class => UpsertAsync<CharacterClass>(category, rows, cancellationToken),
            CompendiumCategory.Race => UpsertAsync<Race>(category, rows, cancellationToken),
            CompendiumCategory.Background => UpsertAsync<Background>(category, rows, cancellationToken),
            CompendiumCategory.Feat => UpsertAsync<Feat>(category, rows, cancellationToken),
            CompendiumCategory.Condition => UpsertAsync<Condition>(category, rows, cancellationToken),
            CompendiumCategory.Book => UpsertAsync<Book>(category, rows, cancellationToken),
            CompendiumCategory.Adventure => UpsertAsync<Adventure>(category, rows, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };

    private async Task UpsertAsync<TEntity>(CompendiumCategory category, IReadOnlyList<ICompendiumRow> rows, CancellationToken cancellationToken)
        where TEntity : CompendiumEntry
    {
        var set = db.Set<TEntity>();
        var counts = report[category];

        foreach (var batch in rows.Chunk(BatchSize))
        {
            var ids = batch.Select(row => row.Id).ToList();
            // The importer owns every official row and must see homebrew to refuse touching it.
            var existing = await set.IgnoreQueryFilters().Where(entry => ids.Contains(entry.Id)).ToDictionaryAsync(entry => entry.Id, cancellationToken);

            foreach (var row in batch)
            {
                if (!existing.TryGetValue(row.Id, out var entity))
                {
                    var created = (TEntity)row.Create();
                    created.SetDescription(descriptions[row.Id]);
                    set.Add(created);
                    counts.Imported++;
                    continue;
                }

                // Keys of homebrew and official content never overlap, so this only trips on a corrupted row.
                if (entity.OwnerUserId is not null)
                {
                    throw new ImportException($"{category.ToKeyword()} '{entity.Key}' ({entity.Language}) is homebrew and cannot be overwritten.");
                }

                row.Update(entity);
                entity.SetDescription(descriptions[row.Id]);
            }

            db.ChangeTracker.DetectChanges();
            foreach (var entity in existing.Values)
            {
                if (db.Entry(entity).State == EntityState.Modified)
                {
                    counts.Updated++;
                }
                else
                {
                    counts.Unchanged++;
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }

        var imported = rows.Select(row => row.Id).ToHashSet();
        var official = await set.IgnoreQueryFilters().AsNoTracking()
            .Where(entry => entry.OwnerUserId == null)
            .Select(entry => entry.Id)
            .ToListAsync(cancellationToken);
        counts.MissingFromSource = official.Count(id => !imported.Contains(id));
    }
}
