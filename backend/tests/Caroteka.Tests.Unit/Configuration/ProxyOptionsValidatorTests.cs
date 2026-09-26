using Caroteka.Api.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace Caroteka.Tests.Unit.Configuration;

public class ProxyOptionsValidatorTests
{
    [Fact]
    public void Accepts_valid_proxies_and_networks()
    {
        var result = Validate("Production", new ProxyOptions
        {
            KnownProxies = ["10.0.0.5", "::1"],
            KnownNetworks = ["172.18.0.0/16"],
        });

        result.Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Rejects_malformed_proxy_entries()
    {
        var result = Validate("Production", new ProxyOptions
        {
            KnownProxies = ["nginx"],
            KnownNetworks = ["172.18.0.0/99"],
        });

        result.Failures.ShouldNotBeNull();
        result.Failures.Count().ShouldBe(2);
    }

    [Theory]
    [InlineData("Production", new[] { "10.0.0.2" }, new string[0], false, true)]
    [InlineData("Production", new string[0], new[] { "172.18.0.0/16" }, false, true)]
    [InlineData("Production", new string[0], new string[0], true, true)]
    [InlineData("Production", new string[0], new string[0], false, false)]
    [InlineData("Staging", new string[0], new string[0], false, false)]
    [InlineData("Development", new string[0], new string[0], false, true)]
    [InlineData("Testing", new string[0], new string[0], false, true)]
    public void Requires_trusted_proxy_or_explicit_direct_exposure_outside_development(
        string environment, string[] proxies, string[] networks, bool directExposure, bool expectedValid)
    {
        var result = Validate(environment, new ProxyOptions
        {
            KnownProxies = proxies,
            KnownNetworks = networks,
            DirectExposure = directExposure,
        });

        result.Succeeded.ShouldBe(expectedValid);
        if (!expectedValid)
        {
            result.FailureMessage.ShouldNotBeNull().ShouldContain("ForwardedHeaders:DirectExposure");
        }
    }

    private static ValidateOptionsResult Validate(string environment, ProxyOptions options) =>
        new ProxyOptionsValidator(new TestHostEnvironment(environment)).Validate(null, options);
}
