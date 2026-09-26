using Microsoft.Extensions.Options;

namespace Caroteka.Api.Infrastructure.Configuration;

public sealed class FrontendCorsOptions
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; set; } = [];
}

public sealed class FrontendCorsOptionsValidator(IHostEnvironment environment) : IValidateOptions<FrontendCorsOptions>
{
    public ValidateOptionsResult Validate(string? name, FrontendCorsOptions options)
    {
        var failures = new List<string>();
        var allowHttp = environment.IsDevelopmentOrTesting();

        foreach (var origin in options.AllowedOrigins)
        {
            if (origin.Contains('*', StringComparison.Ordinal))
            {
                failures.Add($"Cors:AllowedOrigins must not contain wildcards ('{origin}').");
                continue;
            }

            var isOrigin = Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                && uri.AbsolutePath == "/"
                && string.IsNullOrEmpty(uri.Query)
                && !origin.EndsWith('/');

            if (!isOrigin)
            {
                failures.Add($"Cors:AllowedOrigins entry '{origin}' must be a scheme and host without a path, e.g. https://caroteka.cz.");
            }
            else if (uri!.Scheme != Uri.UriSchemeHttps && !allowHttp)
            {
                // Credentials are allowed, so a plain-http origin would expose cookies to network attackers.
                failures.Add($"Cors:AllowedOrigins entry '{origin}' must use https outside Development.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
