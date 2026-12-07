using Caroteka.Api.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Identity;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;

    public int FamilyMaxDays { get; set; } = 30;

    public int LockoutMaxAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    public int CleanupIntervalHours { get; set; } = 6;

    public RefreshCookieOptions RefreshCookie { get; set; } = new();

    public PasswordHashingOptions PasswordHashing { get; set; } = new();
}

public sealed class RefreshCookieOptions
{
    public const string CookieName = "__Secure-caroteka_rt";
    public const string CookiePath = "/api/v1/auth";

    public SameSiteMode SameSite { get; set; } = SameSiteMode.Strict;
}

public sealed class PasswordHashingOptions
{
    public const int MinimumProductionMemoryKiB = 19456;
    public const int MinimumProductionIterations = 2;
    public const int MinimumProductionParallelism = 1;
    public const int MaximumMemoryKiB = 524288;
    public const int MaximumQueueTimeoutSeconds = 60;

    public int MemoryKiB { get; set; } = MinimumProductionMemoryKiB;

    public int Iterations { get; set; } = MinimumProductionIterations;

    public int Parallelism { get; set; } = MinimumProductionParallelism;

    public int MaxConcurrency { get; set; } = 4;

    public int QueueTimeoutSeconds { get; set; } = 10;
}

public sealed class AuthOptionsValidator(IHostEnvironment environment) : IValidateOptions<AuthOptions>
{
    public ValidateOptionsResult Validate(string? name, AuthOptions options)
    {
        var failures = new List<string>();

        if (options.AccessTokenMinutes <= 0)
        {
            failures.Add("Auth:AccessTokenMinutes must be positive.");
        }

        if (options.RefreshTokenDays <= 0)
        {
            failures.Add("Auth:RefreshTokenDays must be positive.");
        }

        if (options.FamilyMaxDays < options.RefreshTokenDays)
        {
            failures.Add("Auth:FamilyMaxDays must be at least Auth:RefreshTokenDays.");
        }

        if (options.LockoutMaxAttempts <= 0)
        {
            failures.Add("Auth:LockoutMaxAttempts must be positive.");
        }

        if (options.LockoutMinutes <= 0)
        {
            failures.Add("Auth:LockoutMinutes must be positive.");
        }

        if (options.CleanupIntervalHours <= 0)
        {
            failures.Add("Auth:CleanupIntervalHours must be positive.");
        }

        if (!Enum.IsDefined(options.RefreshCookie.SameSite) || options.RefreshCookie.SameSite == SameSiteMode.Unspecified)
        {
            failures.Add("Auth:RefreshCookie:SameSite must be Strict, Lax, or None.");
        }

        var hashing = options.PasswordHashing;
        if (hashing.MemoryKiB < 8 * Math.Max(1, hashing.Parallelism) || hashing.MemoryKiB > PasswordHashingOptions.MaximumMemoryKiB)
        {
            failures.Add($"Auth:PasswordHashing:MemoryKiB must be between {8 * Math.Max(1, hashing.Parallelism)} and {PasswordHashingOptions.MaximumMemoryKiB}.");
        }

        if (hashing.Iterations <= 0)
        {
            failures.Add("Auth:PasswordHashing:Iterations must be positive.");
        }

        if (hashing.Parallelism <= 0)
        {
            failures.Add("Auth:PasswordHashing:Parallelism must be positive.");
        }

        if (hashing.MaxConcurrency <= 0)
        {
            failures.Add("Auth:PasswordHashing:MaxConcurrency must be positive.");
        }

        if (hashing.QueueTimeoutSeconds is <= 0 or > PasswordHashingOptions.MaximumQueueTimeoutSeconds)
        {
            failures.Add($"Auth:PasswordHashing:QueueTimeoutSeconds must be between 1 and {PasswordHashingOptions.MaximumQueueTimeoutSeconds}.");
        }

        if (!environment.IsDevelopmentOrTesting())
        {
            if (hashing.MemoryKiB < PasswordHashingOptions.MinimumProductionMemoryKiB)
            {
                failures.Add($"Auth:PasswordHashing:MemoryKiB must be at least {PasswordHashingOptions.MinimumProductionMemoryKiB} outside Development/Testing.");
            }

            if (hashing.Iterations < PasswordHashingOptions.MinimumProductionIterations)
            {
                failures.Add($"Auth:PasswordHashing:Iterations must be at least {PasswordHashingOptions.MinimumProductionIterations} outside Development/Testing.");
            }

            if (hashing.Parallelism < PasswordHashingOptions.MinimumProductionParallelism)
            {
                failures.Add($"Auth:PasswordHashing:Parallelism must be at least {PasswordHashingOptions.MinimumProductionParallelism} outside Development/Testing.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
