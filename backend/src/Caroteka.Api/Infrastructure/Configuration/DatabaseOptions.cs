using Microsoft.Extensions.Options;
using Npgsql;

namespace Caroteka.Api.Infrastructure.Configuration;

public sealed class DatabaseOptions
{
    public const string SectionName = "ConnectionStrings";

    public string Default { get; set; } = string.Empty;
}

public sealed class DatabaseOptionsValidator : IValidateOptions<DatabaseOptions>
{
    public ValidateOptionsResult Validate(string? name, DatabaseOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Default))
        {
            return ValidateOptionsResult.Fail(
                "ConnectionStrings:Default is not configured. Set it via user-secrets in development or the ConnectionStrings__Default environment variable.");
        }

        try
        {
            var builder = new NpgsqlConnectionStringBuilder(options.Default);
            if (string.IsNullOrWhiteSpace(builder.Host))
            {
                return ValidateOptionsResult.Fail("ConnectionStrings:Default must specify a Host.");
            }
        }
        catch (ArgumentException)
        {
            // The exception text may echo the password, so it is not passed on.
            return ValidateOptionsResult.Fail("ConnectionStrings:Default is not a valid PostgreSQL connection string.");
        }

        return ValidateOptionsResult.Success;
    }
}
