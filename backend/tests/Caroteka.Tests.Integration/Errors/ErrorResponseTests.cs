using System.Net;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Errors;

public class ErrorResponseTests(TestEndpointsFactory factory) : IClassFixture<TestEndpointsFactory>
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/api/v1/test/domain-error", HttpStatusCode.UnprocessableEntity, "Character level cannot exceed 20.")]
    [InlineData("/api/v1/test/not-found", HttpStatusCode.NotFound, "Character was not found.")]
    [InlineData("/api/v1/test/forbidden", HttpStatusCode.Forbidden, "Only the campaign's DM can do this.")]
    public async Task Known_exceptions_map_to_problem_details(string path, HttpStatusCode status, string detail)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, _cancellationToken);

        response.StatusCode.ShouldBe(status);
        var problem = await ProblemJson.ReadAsync(response);
        problem.GetProperty("status").GetInt32().ShouldBe((int)status);
        problem.GetProperty("detail").GetString().ShouldBe(detail);
        problem.GetProperty("instance").GetString().ShouldBe(path);
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        problem.GetProperty("correlationId").GetString().ShouldBe(response.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact]
    public async Task Unexpected_exception_returns_500_without_details()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/test/crash", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync(_cancellationToken);
        body.ShouldNotContain("hunter2");
        var problem = await ProblemJson.ReadAsync(response);
        problem.TryGetProperty("detail", out _).ShouldBeFalse();
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Unexpected_exception_in_production_hides_details()
    {
        using var production = new TestEndpointsFactory().WithEnvironment("Production");
        using var client = production.CreateClient();

        using var response = await client.GetAsync("/api/v1/test/crash", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync(_cancellationToken);
        body.ShouldNotContain("hunter2");
        body.ShouldNotContain("InvalidOperationException");
        body.ShouldContain("\"traceId\"");
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/nothing-here", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ProblemJson.ReadAsync(response)).GetProperty("status").GetInt32().ShouldBe(404);
    }
}
