using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Security;

public class CorsTests(CarotekaApiFactory factory) : IClassFixture<CarotekaApiFactory>
{
    [Fact]
    public async Task Preflight_from_configured_origin_is_allowed()
    {
        using var response = await SendPreflightAsync(CarotekaApiFactory.AllowedOrigin);

        response.Headers.GetValues("Access-Control-Allow-Origin").ShouldBe([CarotekaApiFactory.AllowedOrigin]);
        response.Headers.GetValues("Access-Control-Allow-Credentials").ShouldBe(["true"]);
    }

    [Fact]
    public async Task Preflight_from_unknown_origin_is_not_allowed()
    {
        using var response = await SendPreflightAsync("https://evil.example");

        response.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    private async Task<HttpResponseMessage> SendPreflightAsync(string origin)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/health/live");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
