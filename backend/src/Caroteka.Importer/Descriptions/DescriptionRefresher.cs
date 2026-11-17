using System.Text.Json.Nodes;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.Markdown;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Importer.Descriptions;

// Re-renders description_md of the official records from their stored data_json, e.g. after a renderer
// change, without the 5e.tools or Czech source files. Homebrew is never read or written.
internal static class DescriptionRefresher
{
    private const int BatchSize = 500;

    public static async Task<DescriptionReport> RunAsync(bool dryRun, Func<ApplicationDbContext> createDbContext, CancellationToken cancellationToken)
    {
        await using var db = createDbContext();
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        var pending = await db.Database.GetPendingMigrationsAsync(cancellationToken);
        if (pending.Any())
        {
            throw new ImportException($"The database schema is not up to date; apply migrations first ({string.Join(", ", pending)}).");
        }

        var report = new DescriptionReport();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var targets = new List<LinkTarget>();
        foreach (var category in Enum.GetValues<CompendiumCategory>())
        {
            targets.AddRange(await TargetsAsync(db, category, cancellationToken));
        }

        var renderer = new DescriptionRenderer(new LinkIndex(targets));
        foreach (var category in Enum.GetValues<CompendiumCategory>())
        {
            await RefreshAsync(db, category, renderer, dryRun, report, cancellationToken);
        }

        if (dryRun || report.HasFailures)
        {
            await transaction.RollbackAsync(cancellationToken);
        }
        else
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return report;
    }

    private static Task<List<LinkTarget>> TargetsAsync(ApplicationDbContext db, CompendiumCategory category, CancellationToken cancellationToken) =>
        category switch
        {
            CompendiumCategory.Spell => TargetsAsync<Spell>(db, category, cancellationToken),
            CompendiumCategory.Monster => TargetsAsync<Monster>(db, category, cancellationToken),
            CompendiumCategory.Item => TargetsAsync<Item>(db, category, cancellationToken),
            CompendiumCategory.Class => TargetsAsync<CharacterClass>(db, category, cancellationToken),
            CompendiumCategory.Race => TargetsAsync<Race>(db, category, cancellationToken),
            CompendiumCategory.Background => TargetsAsync<Background>(db, category, cancellationToken),
            CompendiumCategory.Feat => TargetsAsync<Feat>(db, category, cancellationToken),
            CompendiumCategory.Condition => TargetsAsync<Condition>(db, category, cancellationToken),
            CompendiumCategory.Book => TargetsAsync<Book>(db, category, cancellationToken),
            CompendiumCategory.Adventure => TargetsAsync<Adventure>(db, category, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };

    private static Task<List<LinkTarget>> TargetsAsync<TEntity>(ApplicationDbContext db, CompendiumCategory category, CancellationToken cancellationToken)
        where TEntity : CompendiumEntry =>
        db.Set<TEntity>().IgnoreQueryFilters().AsNoTracking()
            .Where(entry => entry.OwnerUserId == null)
            .Select(entry => new LinkTarget(category, entry.Key, entry.Language, entry.IsSrd, entry.Source))
            .ToListAsync(cancellationToken);

    private static Task RefreshAsync(
        ApplicationDbContext db, CompendiumCategory category, DescriptionRenderer renderer, bool dryRun, DescriptionReport report, CancellationToken cancellationToken) =>
        category switch
        {
            CompendiumCategory.Spell => RefreshAsync<Spell>(db, category, renderer, dryRun, report, cancellationToken),
            CompendiumCategory.Monster => RefreshAsync<Monster>(db, category, renderer, dryRun, report, cancellationToken),
            CompendiumCategory.Item => RefreshAsync<Item>(db, category, renderer, dryRun, report, cancellationToken),
            CompendiumCategory.Class => RefreshAsync<CharacterClass>(db, category, renderer, dryRun, report, cancellationToken),
            CompendiumCategory.Race => RefreshAsync<Race>(db, category, renderer, dryRun, report, cancellationToken),
            CompendiumCategory.Background => RefreshAsync<Background>(db, category, renderer, dryRun, report, cancellationToken),
            CompendiumCategory.Feat => RefreshAsync<Feat>(db, category, renderer, dryRun, report, cancellationToken),
            CompendiumCategory.Condition => RefreshAsync<Condition>(db, category, renderer, dryRun, report, cancellationToken),
            CompendiumCategory.Book => RefreshAsync<Book>(db, category, renderer, dryRun, report, cancellationToken),
            CompendiumCategory.Adventure => RefreshAsync<Adventure>(db, category, renderer, dryRun, report, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };

    private static async Task RefreshAsync<TEntity>(
        ApplicationDbContext db, CompendiumCategory category, DescriptionRenderer renderer, bool dryRun, DescriptionReport report, CancellationToken cancellationToken)
        where TEntity : CompendiumEntry
    {
        var counts = report[category];
        var official = db.Set<TEntity>().IgnoreQueryFilters().Where(entry => entry.OwnerUserId == null).OrderBy(entry => entry.Id);

        // Only description_md changes, so the id order is stable across batches.
        for (var offset = 0; ; offset += BatchSize)
        {
            var batch = await official.Skip(offset).Take(BatchSize).ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                break;
            }

            foreach (var entry in batch)
            {
                string? markdown;
                try
                {
                    var data = (JsonObject)JsonNode.Parse(entry.DataJson)!;
                    markdown = renderer.Render(category, data, entry.Language, entry.IsSrd, entry.IsSrd ? report.AddNonSrdReference : null);
                }
                catch (InvalidOperationException exception)
                {
                    counts.Failures.Add($"'{entry.Key}' ({entry.Language}): {exception.Message}");
                    continue;
                }

                if (string.Equals(markdown, entry.DescriptionMd, StringComparison.Ordinal))
                {
                    counts.Unchanged++;
                    continue;
                }

                entry.SetDescription(markdown);
                counts.Updated++;
            }

            if (!dryRun)
            {
                db.ChangeTracker.DetectChanges();
                await db.SaveChangesAsync(cancellationToken);
            }

            db.ChangeTracker.Clear();
        }
    }
}
