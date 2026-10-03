using System.Net;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace Caroteka.Tests.Integration.Security;

public class ForwardedHeadersTests
{
    private static readonly IPAddress KnownProxy = IPAddress.Parse("10.0.0.2");
    private static readonly IPAddress UnknownProxy = IPAddress.Parse("10.0.0.99");

    [Fact]
    public async Task Clients_behind_known_proxy_get_separate_rate_limit_buckets()
    {
        using var factory = CreateFactory(permitLimit: 1);

        (await SendAsync(factory, KnownProxy, forwardedFor: "203.0.113.1")).ShouldBe(StatusCodes.Status404NotFound);
        (await SendAsync(factory, KnownProxy, forwardedFor: "203.0.113.1")).ShouldBe(StatusCodes.Status429TooManyRequests);
        (await SendAsync(factory, KnownProxy, forwardedFor: "203.0.113.2")).ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task Forwarded_for_from_unknown_proxy_is_ignored()
    {
        using var factory = CreateFactory(permitLimit: 1);

        (await SendAsync(factory, UnknownProxy, forwardedFor: "203.0.113.1")).ShouldBe(StatusCodes.Status404NotFound);
        (await SendAsync(factory, UnknownProxy, forwardedFor: "203.0.113.2")).ShouldBe(StatusCodes.Status429TooManyRequests);
    }

    [Fact]
    public async Task Only_the_last_hop_is_trusted()
    {
        using var factory = CreateFactory(permitLimit: 1);

        // The client prepends a spoofed address; the proxy appends the real one.
        (await SendAsync(factory, KnownProxy, forwardedFor: "198.51.100.7, 203.0.113.1")).ShouldBe(StatusCodes.Status404NotFound);
        (await SendAsync(factory, KnownProxy, forwardedFor: "198.51.100.8, 203.0.113.1")).ShouldBe(StatusCodes.Status429TooManyRequests);
    }

    [Theory]
    [InlineData("10.0.0.2", true)]
    [InlineData("10.0.0.99", false)]
    public async Task Forwarded_https_scheme_is_honoured_only_from_known_proxy(string remoteAddress, bool trusted)
    {
        using var factory = CreateFactory(permitLimit: 100).WithSetting("AllowedHosts", "api.caroteka.test");

        var context = await factory.Server.SendAsync(http =>
        {
            Prepare(http, IPAddress.Parse(remoteAddress), "203.0.113.1", "/health/live");
            http.Request.Host = new HostString("api.caroteka.test");
            http.Request.Headers["X-Forwarded-Proto"] = "https";
        }, TestContext.Current.CancellationToken);

        context.Request.Scheme.ShouldBe(trusted ? "https" : "http");
        context.Connection.RemoteIpAddress.ShouldBe(IPAddress.Parse(trusted ? "203.0.113.1" : remoteAddress));
        context.Response.Headers.ContainsKey("Strict-Transport-Security").ShouldBe(trusted);
    }

    [Theory]
    [InlineData("172.20.5.9", true)]
    [InlineData("172.21.0.1", false)]
    public async Task Proxies_inside_known_network_are_trusted(string remoteAddress, bool trusted)
    {
        using var factory = new CarotekaApiFactory()
            .WithSetting("ForwardedHeaders:DirectExposure", "false")
            .WithSetting("ForwardedHeaders:KnownNetworks:0", "172.20.0.0/16");

        var context = await factory.Server.SendAsync(http =>
        {
            Prepare(http, IPAddress.Parse(remoteAddress), "203.0.113.1", "/health/live");
            http.Request.Headers["X-Forwarded-Proto"] = "https";
        }, TestContext.Current.CancellationToken);

        context.Request.Scheme.ShouldBe(trusted ? "https" : "http");
        context.Connection.RemoteIpAddress.ShouldBe(IPAddress.Parse(trusted ? "203.0.113.1" : remoteAddress));
    }

    private static CarotekaApiFactory CreateFactory(int permitLimit) => new CarotekaApiFactory()
        .WithSetting("ForwardedHeaders:DirectExposure", "false")
        .WithSetting("ForwardedHeaders:KnownProxies:0", KnownProxy.ToString())
        .WithSetting("RateLimiting:Global:PermitLimit", permitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static async Task<int> SendAsync(CarotekaApiFactory factory, IPAddress remoteAddress, string forwardedFor)
    {
        var context = await factory.Server.SendAsync(
            http => Prepare(http, remoteAddress, forwardedFor, "/does-not-exist"),
            TestContext.Current.CancellationToken);

        return context.Response.StatusCode;
    }

    private static void Prepare(HttpContext http, IPAddress remoteAddress, string forwardedFor, string path)
    {
        http.Request.Method = HttpMethods.Get;
        http.Request.Scheme = "http";
        http.Request.Host = new HostString("localhost");
        http.Request.Path = path;
        http.Connection.RemoteIpAddress = remoteAddress;
        http.Request.Headers["X-Forwarded-For"] = forwardedFor;
    }
}
