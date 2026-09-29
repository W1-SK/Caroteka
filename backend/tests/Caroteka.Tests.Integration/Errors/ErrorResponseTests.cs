using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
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
    public async Task Invalid_body_returns_422_with_field_errors()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/test/validated", new { name = "", level = 99 }, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await ProblemJson.ReadAsync(response);
        var errors = problem.GetProperty("errors");
        errors.TryGetProperty("name", out _).ShouldBeTrue();
        errors.TryGetProperty("level", out _).ShouldBeTrue();
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        problem.GetProperty("correlationId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Missing_required_field_is_a_validation_error_not_a_binding_error()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/test/validated", new { level = 5 }, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Valid_body_passes_validation()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/test/validated", new { name = "Gandalf", level = 20 }, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{\"name\":\"Gandalf\",\"level\":\"twenty\"}")]
    public async Task Unreadable_body_returns_400_without_parser_internals(string json)
    {
        using var client = factory.CreateClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/api/v1/test/validated", content, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync(_cancellationToken);
        body.ShouldNotContain("System.");
        body.ShouldNotContain("LineNumber");
        var problem = await ProblemJson.ReadAsync(response);
        problem.GetProperty("title").GetString().ShouldBe("The request could not be read.");
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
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
