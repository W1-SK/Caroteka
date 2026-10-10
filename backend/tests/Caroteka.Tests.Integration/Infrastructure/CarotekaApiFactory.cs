using Caroteka.Api.Infrastructure.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.CommandLine;
using Microsoft.Extensions.Configuration.EnvironmentVariables;

namespace Caroteka.Tests.Integration.Infrastructure;

public class CarotekaApiFactory : WebApplicationFactory<Program>
{
    public const string AllowedOrigin = "https://app.caroteka.test";

    private string _environment = HostEnvironmentExtensions.Testing;

    private readonly Dictionary<string, string?> _settings = new()
    {
        ["AllowedHosts"] = "localhost",
        ["ApiDocs:Enabled"] = "false",
        ["Jwt:Secret"] = "integration-test-secret-0123456789abcdef",
        ["Jwt:Issuer"] = "caroteka-tests",
        ["Jwt:Audience"] = "caroteka-tests",
        ["ConnectionStrings:Default"] = "Host=localhost;Port=1;Database=caroteka_tests;Username=tests;Password=tests",
        ["Cors:AllowedOrigins:0"] = AllowedOrigin,
        ["ForwardedHeaders:DirectExposure"] = "true",
        ["Compendium:SrdOnly"] = "false",
        ["RateLimiting:Global:PermitLimit"] = "1000",
        ["RateLimiting:Global:WindowSeconds"] = "60",
        ["RateLimiting:Auth:PermitLimit"] = "1000",
        ["RateLimiting:Auth:WindowSeconds"] = "60",
        ["RateLimiting:Join:PermitLimit"] = "1000",
        ["RateLimiting:Join:WindowSeconds"] = "60",
    };

    public CarotekaApiFactory WithSetting(string key, string? value)
    {
        _settings[key] = value;
        return this;
    }

    public CarotekaApiFactory WithEnvironment(string environment)
    {
        _environment = environment;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // A dedicated environment keeps developer user-secrets and appsettings.Development.json out of tests.
        builder.UseEnvironment(_environment);

        builder.ConfigureAppConfiguration(configuration =>
        {
            // Environment variables of a developer machine or CI runner must not change test behaviour.
            var external = configuration.Sources
                .Where(source => source is EnvironmentVariablesConfigurationSource or CommandLineConfigurationSource)
                .ToList();

            foreach (var source in external)
            {
                configuration.Sources.Remove(source);
            }

            configuration.AddInMemoryCollection(_settings);
        });
    }
}
