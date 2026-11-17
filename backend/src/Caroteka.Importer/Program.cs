using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Importer.Descriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Caroteka.Importer;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var renderDescriptions = args.Length > 0 && args[0] == RenderDescriptionsOptions.Command;
        ImportOptions? import = null;
        RenderDescriptionsOptions? render = null;
        try
        {
            if (renderDescriptions)
            {
                render = RenderDescriptionsOptions.Parse(args[1..]);
            }
            else
            {
                import = ImportOptions.Parse(args);
            }
        }
        catch (ArgumentException exception)
        {
            await Console.Error.WriteLineAsync(exception.Message);
            await Console.Error.WriteLineAsync(ImportOptions.Usage);
            return 2;
        }

        // An import dry run never touches the database; render-descriptions always reads it.
        var needsDatabase = render is not null || !import!.DryRun;
        Func<ApplicationDbContext>? createDbContext = null;
        if (needsDatabase)
        {
            var connectionString = ResolveConnectionString(render?.ConnectionString ?? import!.ConnectionString);
            if (connectionString is null)
            {
                await Console.Error.WriteLineAsync(render is null
                    ? "No connection string: set ConnectionStrings__Default or the API user secrets (or run with --dry-run)."
                    : "No connection string: set ConnectionStrings__Default or the API user secrets.");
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

            if (render is not null)
            {
                var descriptions = await DescriptionRefresher.RunAsync(render.DryRun, createDbContext!, cancellation.Token);
                Console.WriteLine(descriptions.Render(render.DryRun));
                return descriptions.HasFailures ? 1 : 0;
            }

            var report = await ImportRunner.RunAsync(import!, createDbContext, cancellation.Token);
            Console.WriteLine(report.Render(import!.DryRun || report.HasFailures));
            if (report.HasFailures)
            {
                await Console.Error.WriteLineAsync("Import failed; nothing was written.");
                return 1;
            }

            return 0;
        }
        catch (ImportException exception)
        {
            await Console.Error.WriteLineAsync($"{(render is null ? "Import" : "Rendering")} failed; nothing was written: {exception.Message}");
            return 1;
        }
    }

    private static string? ResolveConnectionString(string? option)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();
        var connectionString = option ?? configuration.GetConnectionString("Default");
        return string.IsNullOrWhiteSpace(connectionString) ? null : connectionString;
    }
}
