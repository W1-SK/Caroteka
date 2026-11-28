using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Npgsql;

namespace Caroteka.Tests.Integration.Security;

// Role claims are re-read from the database on every request, so these checks need a real user row.
public class RoleAuthorizationTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Insufficient_role_returns_403_problem_json_until_the_role_is_granted()
    {
        using var factory = new TestEndpointsFactory().WithSetting("ConnectionStrings:Default", Database.ConnectionString);
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

        using var register = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "tester@caroteka.test",
            userName = "tester",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);
        register.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var doc = JsonDocument.Parse(await register.Content.ReadAsStringAsync(_cancellationToken));
        var userId = doc.RootElement.GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("accessToken").GetString());

        using (var forbidden = await client.GetAsync("/api/v1/test/admin-only", _cancellationToken))
        {
            forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            var problem = await ProblemJson.ReadAsync(forbidden);
            problem.GetProperty("status").GetInt32().ShouldBe(403);
            problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        }

        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(_cancellationToken);
            await using var command = new NpgsqlCommand("INSERT INTO user_roles (user_id, role) VALUES (@id, 'Admin')", connection);
            command.Parameters.AddWithValue("id", userId);
            await command.ExecuteNonQueryAsync(_cancellationToken);
        }

        using var allowed = await client.GetAsync("/api/v1/test/admin-only", _cancellationToken);
        allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
