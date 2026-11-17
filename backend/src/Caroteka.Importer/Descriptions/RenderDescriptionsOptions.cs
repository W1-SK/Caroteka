namespace Caroteka.Importer.Descriptions;

internal sealed record RenderDescriptionsOptions(bool DryRun, string? ConnectionString)
{
    public const string Command = "render-descriptions";

    public static RenderDescriptionsOptions Parse(IReadOnlyList<string> args)
    {
        string? connection = null;
        var dryRun = false;

        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--connection" when i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal):
                    connection = args[++i];
                    break;
                case "--connection":
                    throw new ArgumentException("Option '--connection' needs a value.");
                default:
                    throw new ArgumentException($"Unknown option '{args[i]}'.");
            }
        }

        return new RenderDescriptionsOptions(dryRun, connection);
    }
}
