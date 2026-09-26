using System.Net;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Infrastructure.Configuration;

public sealed class ProxyOptions
{
    public const string SectionName = "ForwardedHeaders";

    public string[] KnownProxies { get; set; } = [];

    public string[] KnownNetworks { get; set; } = [];

    public bool DirectExposure { get; set; }
}

public sealed class ProxyOptionsValidator(IHostEnvironment environment) : IValidateOptions<ProxyOptions>
{
    public ValidateOptionsResult Validate(string? name, ProxyOptions options)
    {
        var failures = new List<string>();

        failures.AddRange(options.KnownProxies
            .Where(proxy => !IPAddress.TryParse(proxy, out _))
            .Select(proxy => $"ForwardedHeaders:KnownProxies entry '{proxy}' is not a valid IP address."));

        failures.AddRange(options.KnownNetworks
            .Where(network => !IPNetwork.TryParse(network, out _))
            .Select(network => $"ForwardedHeaders:KnownNetworks entry '{network}' is not a valid CIDR network."));

        // Behind a proxy with no trusted entries every client shares the proxy's IP and thus one rate-limit bucket.
        var noTrustedProxy = options.KnownProxies.Length == 0 && options.KnownNetworks.Length == 0;
        if (noTrustedProxy && !options.DirectExposure && !environment.IsDevelopmentOrTesting())
        {
            failures.Add(
                "ForwardedHeaders:KnownProxies or ForwardedHeaders:KnownNetworks must list the reverse proxy. " +
                "If the API is reachable without a proxy, set ForwardedHeaders:DirectExposure to true.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
