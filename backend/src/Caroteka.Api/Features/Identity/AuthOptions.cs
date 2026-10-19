using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Identity;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public int AccessTokenMinutes { get; set; } = 60;

    public int RefreshTokenDays { get; set; } = 7;

    public int FamilyMaxDays { get; set; } = 30;

    public int LockoutMaxAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    public int CleanupIntervalHours { get; set; } = 6;

    public RefreshCookieOptions RefreshCookie { get; set; } = new();
}

public sealed class RefreshCookieOptions
{
    public const string CookieName = "__Secure-caroteka_rt";
    public const string CookiePath = "/api/v1/auth";

    public SameSiteMode SameSite { get; set; } = SameSiteMode.Strict;
}

public sealed class AuthOptionsValidator : IValidateOptions<AuthOptions>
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

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
