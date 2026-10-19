using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.IdentityModel.Tokens;

namespace Caroteka.Tests.Integration.Security;

public class AuthenticationTests(TestEndpointsFactory factory) : IClassFixture<TestEndpointsFactory>
{
    private const string TestSecret = "integration-test-secret-0123456789abcdef";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Protected_endpoint_without_token_returns_401_problem_json()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/test/protected", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var problem = await ProblemJson.ReadAsync(response);
        problem.GetProperty("status").GetInt32().ShouldBe(401);
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        problem.GetProperty("correlationId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Invalid_bearer_token_returns_401_problem_json()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not.a.jwt");

        using var response = await client.GetAsync("/api/v1/test/protected", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var problem = await ProblemJson.ReadAsync(response);
        problem.GetProperty("status").GetInt32().ShouldBe(401);
    }

    [Fact]
    public async Task Expired_token_beyond_clock_skew_returns_401()
    {
        using var client = factory.CreateClient();
        var token = CreateToken("Player", expiresAt: DateTime.UtcNow.AddMinutes(-2));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync("/api/v1/test/protected", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Insufficient_role_returns_403_problem_json()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Player"));

        using var response = await client.GetAsync("/api/v1/test/admin-only", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var problem = await ProblemJson.ReadAsync(response);
        problem.GetProperty("status").GetInt32().ShouldBe(403);
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Admin_role_can_access_admin_endpoint()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Admin"));

        using var response = await client.GetAsync("/api/v1/test/admin-only", _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static string CreateToken(string role, DateTime? expiresAt = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString("D")),
            new Claim(JwtRegisteredClaimNames.UniqueName, "tester"),
            new Claim("role", role),
        };

        var token = new JwtSecurityToken(
            issuer: "caroteka-tests",
            audience: "caroteka-tests",
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-5),
            expires: expiresAt ?? DateTime.UtcNow.AddMinutes(30),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
