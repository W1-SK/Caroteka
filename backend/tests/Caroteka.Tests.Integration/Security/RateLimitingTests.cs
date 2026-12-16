using System.Net;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Security;

public class RateLimitingTests
{
    [Fact]
    public async Task Exceeding_global_limit_returns_problem_details_with_retry_after()
    {
        using var factory = new CarotekaApiFactory()
            .WithSetting("RateLimiting:Global:PermitLimit", "2")
            .WithSetting("RateLimiting:Global:WindowSeconds", "60");
        using var client = factory.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;

        for (var i = 0; i < 2; i++)
        {
            using var allowed = await client.GetAsync("/does-not-exist", cancellationToken);
            allowed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var rejected = await client.GetAsync("/does-not-exist", cancellationToken);

        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        rejected.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        rejected.Headers.RetryAfter.ShouldNotBeNull().Delta.ShouldNotBeNull();
        rejected.Headers.RetryAfter!.Delta!.Value.ShouldBeGreaterThan(TimeSpan.Zero);
        var problem = await ProblemJson.ReadAsync(rejected);
        problem.GetProperty("status").GetInt32().ShouldBe(429);
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        problem.GetProperty("correlationId").GetString().ShouldBe(rejected.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact]
    public async Task Liveness_is_not_rate_limited()
    {
        using var factory = new CarotekaApiFactory().WithSetting("RateLimiting:Global:PermitLimit", "1");
        using var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Readiness_is_rate_limited()
    {
        using var factory = new CarotekaApiFactory().WithSetting("RateLimiting:Global:PermitLimit", "1");
        using var client = factory.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;

        // The first call reaches the (unavailable) database; only the limiter outcome of the second matters.
        using var first = await client.GetAsync("/health/ready", cancellationToken);
        using var second = await client.GetAsync("/health/ready", cancellationToken);

        first.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
