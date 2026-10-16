using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Importer;
using Caroteka.Importer.Reporting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Caroteka.Tests.Integration.Importer;

internal static class FixtureImport
{
    public static string Path(string directory) => System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", directory);

    public static Task<ImportReport> RunAsync(string connectionString, ImportScope scope, CancellationToken cancellationToken)
    {
        var options = scope == ImportScope.Full
            ? new ImportOptions(scope, Path("FiveETools"), Path("Czech"), null, DryRun: false, connectionString)
            : new ImportOptions(scope, Path("FiveETools"), null, Path("CzechSrd"), DryRun: false, connectionString);

        return ImportRunner.RunAsync(options, () => CreateDbContext(connectionString), cancellationToken);
    }

    public static ApplicationDbContext CreateDbContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>();
        options.UseCarotekaPostgres(connectionString);
        return new ApplicationDbContext(options.Options, Options.Create(new CompendiumOptions { SrdOnly = false }));
    }
}
