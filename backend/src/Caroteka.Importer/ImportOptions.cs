namespace Caroteka.Importer;

internal sealed record ImportOptions(
    ImportScope Scope,
    string FiveEToolsPath,
    string? CzechPath,
    string? CzechSrdPath,
    bool DryRun,
    string? ConnectionString)
{
    public const string Usage = """
        Usage: Caroteka.Importer --scope srd|full --data-5etools <path> [options]
               Caroteka.Importer render-descriptions [--dry-run] [--connection <value>]

          --scope srd|full        srd: SRD 5.1 records only (public deployments); full: all 2014 content
          --data-5etools <path>   5e.tools "data" directory
          --data-cs <path>        Czech data directory (full scope only)
          --cs-srd-path <path>    Czech SRD translation directory (srd scope only)
          --dry-run               parse, resolve and validate everything without touching the database
          --connection <value>    PostgreSQL connection string; avoid it when the string holds a password,
                                  as it ends up in shell history and the process list

        render-descriptions re-renders the Markdown descriptions of the official records from the data stored in
        the database (no source files needed) and writes only the ones that changed; --dry-run only counts them.

        The connection string is read from --connection, the ConnectionStrings__Default environment variable
        or the user secrets of the API project (dotnet user-secrets), in that order. Prefer the last two.
        """;

    public static ImportOptions Parse(IReadOnlyList<string> args)
    {
        ImportScope? scope = null;
        string? fiveETools = null, czech = null, czechSrd = null, connection = null;
        var dryRun = false;

        for (var i = 0; i < args.Count; i++)
        {
            string Value() => i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
                ? args[++i]
                : throw new ArgumentException($"Option '{args[i]}' needs a value.");

            switch (args[i])
            {
                case "--scope":
                    scope = Value() switch
                    {
                        "srd" => ImportScope.Srd,
                        "full" => ImportScope.Full,
                        var other => throw new ArgumentException($"Unknown scope '{other}'; use 'srd' or 'full'."),
                    };
                    break;
                case "--data-5etools":
                    fiveETools = Value();
                    break;
                case "--data-cs":
                    czech = Value();
                    break;
                case "--cs-srd-path":
                    czechSrd = Value();
                    break;
                case "--connection":
                    connection = Value();
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                default:
                    throw new ArgumentException($"Unknown option '{args[i]}'.");
            }
        }

        if (scope is null)
        {
            throw new ArgumentException("--scope is required.");
        }

        if (fiveETools is null)
        {
            throw new ArgumentException("--data-5etools is required.");
        }

        // The full Czech data set is a commercial translation and must never end up in an SRD import.
        if (scope == ImportScope.Srd && czech is not null)
        {
            throw new ArgumentException("--data-cs cannot be used with --scope srd; use --cs-srd-path for a Czech SRD translation.");
        }

        if (scope == ImportScope.Full && czechSrd is not null)
        {
            throw new ArgumentException("--cs-srd-path is only used with --scope srd.");
        }

        return new ImportOptions(scope.Value, fiveETools, czech, czechSrd, dryRun, connection);
    }
}
