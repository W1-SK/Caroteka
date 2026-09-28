using System.Net;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Correlation;

public class CorrelationIdTests(TestEndpointsFactory factory) : IClassFixture<TestEndpointsFactory>
{
    private const string Header = "X-Correlation-Id";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Safe_incoming_id_is_echoed()
    {
        using var response = await SendAsync("/health/live", "frontend-1234.abc");

        response.Headers.GetValues(Header).Single().ShouldBe("frontend-1234.abc");
    }

    [Fact]
    public async Task Missing_id_is_generated()
    {
        using var response = await SendAsync("/health/live", null);

        response.Headers.GetValues(Header).Single().ShouldMatch("^[a-f0-9]{32}$");
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("contains spaces")]
    public async Task Unsafe_id_is_replaced(string incoming)
    {
        using var response = await SendAsync("/health/live", incoming);

        var id = response.Headers.GetValues(Header).Single();
        id.ShouldNotBe(incoming);
        id.ShouldMatch("^[a-f0-9]{32}$");
    }

    [Fact]
    public async Task Too_long_id_is_replaced()
    {
        var incoming = new string('a', 65);

        using var response = await SendAsync("/health/live", incoming);

        response.Headers.GetValues(Header).Single().ShouldNotBe(incoming);
    }

    [Fact]
    public async Task Error_responses_carry_the_same_id_in_header_and_body()
    {
        using var response = await SendAsync("/api/v1/test/crash", "trace-me");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Headers.GetValues(Header).Single().ShouldBe("trace-me");
        (await ProblemJson.ReadAsync(response)).GetProperty("correlationId").GetString().ShouldBe("trace-me");
    }

    private async Task<HttpResponseMessage> SendAsync(string path, string? correlationId)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (correlationId is not null)
        {
            request.Headers.TryAddWithoutValidation(Header, correlationId);
        }

        return await client.SendAsync(request, _cancellationToken);
    }
}
