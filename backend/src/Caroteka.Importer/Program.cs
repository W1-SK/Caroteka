using Caroteka.Domain.Compendium;
using Caroteka.Importer.FiveETools;
using Caroteka.Importer.Mapping;
using Caroteka.Importer.Reporting;

namespace Caroteka.Importer;

public static class Program
{
    public static int Main(string[] args)
    {
        ImportOptions options;
        try
        {
            options = ImportOptions.Parse(args);
        }
        catch (ArgumentException exception)
        {
            Console.Error.WriteLine(exception.Message);
            Console.Error.WriteLine(ImportOptions.Usage);
            return 2;
        }

        // TODO: Czech pairing and the database upsert follow in the next importer step
        if (!options.DryRun)
        {
            Console.Error.WriteLine("Only --dry-run is supported so far.");
            return 2;
        }

        var report = new ImportReport();
        try
        {
            var data = FiveEToolsData.Load(options.FiveEToolsPath);
            var pipeline = new EnglishPipeline(data, options.Scope, report);
            foreach (var category in Enum.GetValues<CompendiumCategory>())
            {
                pipeline.Build(category);
            }

            report.AddSourceWarnings(pipeline.Edition);
        }
        catch (ImportException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }

        Console.WriteLine(report.Render(options.DryRun));
        return report.HasFailures ? 1 : 0;
    }
}
