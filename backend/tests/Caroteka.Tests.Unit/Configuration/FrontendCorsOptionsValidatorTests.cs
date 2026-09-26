using Caroteka.Api.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace Caroteka.Tests.Unit.Configuration;

public class FrontendCorsOptionsValidatorTests
{
    [Fact]
    public void Accepts_explicit_https_origins_in_production()
    {
        var result = Validate("Production", "https://caroteka.cz", "https://www.caroteka.cz");

        result.Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void Accepts_http_origins_in_local_environments(string environment)
    {
        var result = Validate(environment, "http://localhost:5173");

        result.Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Rejects_http_origins_outside_local_environments(string environment)
    {
        var result = Validate(environment, "http://caroteka.cz");

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("must use https");
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://*.caroteka.cz")]
    [InlineData("https://caroteka.cz/")]
    [InlineData("https://caroteka.cz/app")]
    [InlineData("caroteka.cz")]
    [InlineData("ftp://caroteka.cz")]
    public void Rejects_wildcards_and_non_origins(string origin)
    {
        var result = Validate("Development", origin);

        result.Failed.ShouldBeTrue();
    }

    private static ValidateOptionsResult Validate(string environment, params string[] origins) =>
        new FrontendCorsOptionsValidator(new TestHostEnvironment(environment))
            .Validate(null, new FrontendCorsOptions { AllowedOrigins = origins });
}
