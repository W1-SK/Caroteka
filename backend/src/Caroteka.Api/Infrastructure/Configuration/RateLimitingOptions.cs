using Microsoft.Extensions.Options;

namespace Caroteka.Api.Infrastructure.Configuration;

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public FixedWindowLimit Global { get; set; } = new();

    public FixedWindowLimit Auth { get; set; } = new();

    public FixedWindowLimit Join { get; set; } = new();
}

public sealed class FixedWindowLimit
{
    public int PermitLimit { get; set; }

    public int WindowSeconds { get; set; }
}

public sealed class RateLimitingOptionsValidator : IValidateOptions<RateLimitingOptions>
{
    public ValidateOptionsResult Validate(string? name, RateLimitingOptions options)
    {
        var failures = new List<string>();

        Check(nameof(options.Global), options.Global, failures);
        Check(nameof(options.Auth), options.Auth, failures);
        Check(nameof(options.Join), options.Join, failures);

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void Check(string policy, FixedWindowLimit limit, List<string> failures)
    {
        if (limit.PermitLimit <= 0)
        {
            failures.Add($"RateLimiting:{policy}:PermitLimit must be greater than zero.");
        }

        if (limit.WindowSeconds <= 0)
        {
            failures.Add($"RateLimiting:{policy}:WindowSeconds must be greater than zero.");
        }
    }
}
