using System.Text.Json.Nodes;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.Czech;
using Caroteka.Importer.FiveETools;
using Caroteka.Importer.Mapping;
using Caroteka.Importer.Markdown;
using Caroteka.Importer.Persistence;
using Caroteka.Importer.Reporting;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Importer;

internal static class ImportRunner
{
    // Everything is parsed, resolved and validated before the database is touched; any failure aborts
    // the run, and the write itself happens in one transaction.
    public static async Task<ImportReport> RunAsync(
        ImportOptions options,
        Func<ApplicationDbContext>? createDbContext,
        CancellationToken cancellationToken)
    {
        var report = new ImportReport();
        var data = FiveEToolsData.Load(options.FiveEToolsPath);
        var pipeline = new EnglishPipeline(data, options.Scope, report);

        var czechPath = options.Scope == ImportScope.Full ? options.CzechPath : options.CzechSrdPath;
        var czech = czechPath is null ? null : CzechData.Load(czechPath, requireAll: options.Scope == ImportScope.Full);
        if (czech is null)
        {
            report.Warnings.Add(options.Scope == ImportScope.Full
                ? "no --data-cs given: English only."
                : "no --cs-srd-path given: English only.");
        }

        var rows = new Dictionary<CompendiumCategory, List<ICompendiumRow>>();
        foreach (var category in Enum.GetValues<CompendiumCategory>())
        {
            var english = pipeline.Build(category);
            rows[category] = english.Select(entry => entry.Row).ToList();
            if (czech is not null)
            {
                rows[category].AddRange(CzechPairing.Build(
                    category, english, czech.Entries[category], translationIsSrd: options.Scope == ImportScope.Srd, pipeline.SrdReferences, report));
            }
        }

        var descriptions = RenderDescriptions(rows, report);
        report.AddSourceWarnings(pipeline.Edition);
        if (options.DryRun || report.HasFailures)
        {
            return report;
        }

        ArgumentNullException.ThrowIfNull(createDbContext);
        await using var db = createDbContext();
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        var pending = await db.Database.GetPendingMigrationsAsync(cancellationToken);
        if (pending.Any())
        {
            throw new ImportException($"The database schema is not up to date; apply migrations first ({string.Join(", ", pending)}).");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var upserter = new CompendiumUpserter(db, report, descriptions);
        foreach (var (category, categoryRows) in rows)
        {
            await upserter.UpsertAsync(category, categoryRows, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return report;
    }

    // Links point only at records of this import, so the text never refers to a record the import did not write.
    private static Dictionary<Guid, string?> RenderDescriptions(Dictionary<CompendiumCategory, List<ICompendiumRow>> rows, ImportReport report)
    {
        var all = rows.Values.SelectMany(categoryRows => categoryRows).ToList();
        var renderer = new DescriptionRenderer(new LinkIndex(all.Select(row =>
            new LinkTarget(row.Category, row.Header.Key, row.Header.Language, row.Header.IsSrd, row.Header.Source))));

        var descriptions = new Dictionary<Guid, string?>(all.Count);
        foreach (var row in all)
        {
            var header = row.Header;
            try
            {
                var data = (JsonObject)JsonNode.Parse(header.DataJson)!;
                descriptions[row.Id] = renderer.Render(
                    row.Category, data, header.Language, header.IsSrd, header.IsSrd ? report.AddNonSrdReference : null);
            }
            catch (InvalidOperationException exception)
            {
                report.Fail(row.Category, $"description of '{header.Key}' ({header.Language}): {exception.Message}");
            }
        }

        return descriptions;
    }
}
