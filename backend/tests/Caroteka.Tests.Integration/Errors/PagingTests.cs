using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Errors;

public class PagingTests(TestEndpointsFactory factory) : IClassFixture<TestEndpointsFactory>
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Paged_response_has_the_agreed_shape()
    {
        using var client = factory.CreateClient();

        var page = await client.GetFromJsonAsync<JsonElement>("/api/v1/test/paged?page=2&pageSize=10", _cancellationToken);

        page.GetProperty("items").GetArrayLength().ShouldBe(10);
        page.GetProperty("items")[0].GetInt32().ShouldBe(10);
        page.GetProperty("page").GetInt32().ShouldBe(2);
        page.GetProperty("pageSize").GetInt32().ShouldBe(10);
        page.GetProperty("totalCount").GetInt32().ShouldBe(1000);
        page.GetProperty("totalPages").GetInt32().ShouldBe(100);
        page.GetProperty("hasNextPage").GetBoolean().ShouldBeTrue();
        page.GetProperty("hasPreviousPage").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Out_of_range_page_size_is_a_validation_error()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/test/paged?pageSize=500", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ProblemJson.ReadAsync(response)).GetProperty("errors").TryGetProperty("pageSize", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Derived_query_without_own_validator_still_gets_paging_rules()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/test/search?text=fire&pageSize=500", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ProblemJson.ReadAsync(response)).GetProperty("errors").TryGetProperty("pageSize", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Non_numeric_page_is_a_binding_error_without_echoing_the_value()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/test/paged?page=abc%3Cx%3E", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync(_cancellationToken);
        body.ShouldNotContain("abc");
        var errors = (await ProblemJson.ReadAsync(response)).GetProperty("errors");
        errors.EnumerateObject().Select(property => property.Name).ShouldBe(["page"]);
    }
}
