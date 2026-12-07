using Microsoft.Extensions.Options;

namespace Caroteka.Tests.Integration.Infrastructure;

public class StartupValidationTests
{
    [Theory]
    [InlineData("Jwt:Secret", "", "Jwt:Secret is not configured")]
    [InlineData("Jwt:Secret", "too-short", "Jwt:Secret must be at least 32 bytes")]
    [InlineData("ConnectionStrings:Default", "", "ConnectionStrings:Default is not configured")]
    [InlineData("Compendium:DefaultLanguage", "de", "Compendium:DefaultLanguage must be one of: cs, en")]
    [InlineData("RequestLimits:MaxRequestBodyBytes", "0", "RequestLimits:MaxRequestBodyBytes must be between")]
    public void Host_fails_to_start_with_invalid_configuration(string key, string value, string expectedMessage)
    {
        using var factory = new CarotekaApiFactory().WithSetting(key, value);

        var exception = Should.Throw<OptionsValidationException>(() => factory.CreateClient());

        exception.Message.ShouldContain(expectedMessage);
    }

    [Fact]
    public void Production_host_fails_to_start_without_trusted_proxy()
    {
        using var factory = new CarotekaApiFactory()
            .WithEnvironment("Production")
            .WithSetting("ForwardedHeaders:DirectExposure", "false");

        var exception = Should.Throw<OptionsValidationException>(() => factory.CreateClient());

        exception.Message.ShouldContain("ForwardedHeaders:KnownProxies");
    }

    [Fact]
    public void Production_host_fails_to_start_with_http_cors_origin()
    {
        using var factory = new CarotekaApiFactory()
            .WithEnvironment("Production")
            .WithSetting("Cors:AllowedOrigins:0", "http://app.caroteka.test");

        var exception = Should.Throw<OptionsValidationException>(() => factory.CreateClient());

        exception.Message.ShouldContain("must use https");
    }

    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "10.0.0.2")]
    [InlineData("ForwardedHeaders:DirectExposure", "true")]
    public async Task Production_host_starts_with_proxy_or_explicit_direct_exposure(string key, string value)
    {
        using var factory = new CarotekaApiFactory()
            .WithEnvironment("Production")
            .WithSetting("ForwardedHeaders:DirectExposure", "false")
            .WithSetting(key, value);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.ShouldBeTrue();
    }
}
