using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Security;

public class SecurityHeadersTests(CarotekaApiFactory factory) : IClassFixture<CarotekaApiFactory>
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/does-not-exist")]
    public async Task Responses_carry_security_headers(string path)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Header(response, "X-Content-Type-Options").ShouldBe("nosniff");
        Header(response, "X-Frame-Options").ShouldBe("DENY");
        Header(response, "Referrer-Policy").ShouldBe("no-referrer");
        Header(response, "Permissions-Policy").ShouldNotBeNullOrEmpty();
        Header(response, "Content-Security-Policy").ShouldBe("default-src 'none'; frame-ancestors 'none'");
        Header(response, "Cache-Control").ShouldNotBeNull().ShouldContain("no-store");
    }

    [Fact]
    public async Task Endpoint_specific_cache_control_and_csp_are_kept()
    {
        using var customFactory = new CustomHeadersFactory();
        using var client = customFactory.CreateClient();

        using var response = await client.GetAsync(CustomHeadersFactory.Path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        Header(response, "Cache-Control").ShouldBe("public, max-age=60");
        Header(response, "Content-Security-Policy").ShouldBe("default-src 'self'");
        Header(response, "X-Content-Type-Options").ShouldBe("nosniff");
    }

    [Fact]
    public async Task Hsts_is_sent_only_over_https()
    {
        // HSTS skips localhost by design, so the request needs a real host name.
        using var hostFactory = new CarotekaApiFactory().WithSetting("AllowedHosts", "api.caroteka.test");
        using var http = hostFactory.CreateClient(new() { BaseAddress = new Uri("http://api.caroteka.test") });
        using var https = hostFactory.CreateClient(new() { BaseAddress = new Uri("https://api.caroteka.test") });

        using var plain = await http.GetAsync("/health/live", TestContext.Current.CancellationToken);
        using var secure = await https.GetAsync("/health/live", TestContext.Current.CancellationToken);

        plain.Headers.Contains("Strict-Transport-Security").ShouldBeFalse();
        secure.Headers.Contains("Strict-Transport-Security").ShouldBeTrue();
    }

    [Fact]
    public async Task Requests_for_unlisted_host_are_rejected()
    {
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("http://attacker.example") });

        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;

    private sealed class CustomHeadersFactory : CarotekaApiFactory
    {
        public const string Path = "/test/custom-headers";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(services => services.AddTransient<IStartupFilter, CustomHeadersEndpoint>());
        }
    }

    // Appended after the app pipeline so the security headers middleware has already run.
    private sealed class CustomHeadersEndpoint : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Run(context =>
            {
                if (context.Request.Path != CustomHeadersFactory.Path)
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return Task.CompletedTask;
                }

                context.Response.Headers.CacheControl = "public, max-age=60";
                context.Response.Headers.ContentSecurityPolicy = "default-src 'self'";
                return context.Response.WriteAsync("ok");
            });
        };
    }
}
