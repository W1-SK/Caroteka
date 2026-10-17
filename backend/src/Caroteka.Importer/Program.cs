using Caroteka.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Caroteka.Importer;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        ImportOptions options;
        try
        {
            options = ImportOptions.Parse(args);
        }
        catch (ArgumentException exception)
        {
            await Console.Error.WriteLineAsync(exception.Message);
            await Console.Error.WriteLineAsync(ImportOptions.Usage);
            return 2;
        }

        Func<ApplicationDbContext>? createDbContext = null;
        if (!options.DryRun)
        {
            var configuration = new ConfigurationBuilder()
                .AddUserSecrets(typeof(Program).Assembly, optional: true)
                .AddEnvironmentVariables()
                .Build();
            var connectionString = options.ConnectionString ?? configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                await Console.Error.WriteLineAsync(
                    "No connection string: set ConnectionStrings__Default or the API user secrets (or run with --dry-run).");
                return 2;
            }

            createDbContext = () =>
            {
                var builder = new DbContextOptionsBuilder<ApplicationDbContext>();
                builder.UseCarotekaPostgres(connectionString);
                return new ApplicationDbContext(builder.Options);
            };
        }

        try
        {
            using var cancellation = new CancellationTokenSource();
            Console.CancelKeyPress += (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                cancellation.Cancel();
            };

            var report = await ImportRunner.RunAsync(options, createDbContext, cancellation.Token);
            Console.WriteLine(report.Render(options.DryRun || report.HasFailures));
            if (report.HasFailures)
            {
                await Console.Error.WriteLineAsync("Import failed; nothing was written.");
                return 1;
            }

            return 0;
        }
        catch (ImportException exception)
        {
            await Console.Error.WriteLineAsync($"Import failed; nothing was written: {exception.Message}");
            return 1;
        }
    }
}
