using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Identity;

public class AdminEndpointsTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Non_admin_is_forbidden_from_admin_endpoints()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (jwt, _, userId) = await RegisterAsync(client, "player@caroteka.test", "Player_1");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        (await client.GetAsync("/api/v1/admin/users", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.PutAsync($"/api/v1/admin/users/{userId}/roles/DungeonMaster", null, _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.DeleteAsync($"/api/v1/admin/users/{userId}/roles/DungeonMaster", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Cli_bootstrap_grants_admin_idempotently_and_rejects_unknown_email()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        await RegisterAsync(client, "admin@caroteka.test", "AdminUser");

        var exitUnknown = await CliAdminBootstrap.RunAsync(
            ["admin", "grant", "--email", "missing@caroteka.test", $"--ConnectionStrings:Default={Database.ConnectionString}"],
            _cancellationToken);
        exitUnknown.ShouldBe(1);

        var exitMissingArg = await CliAdminBootstrap.RunAsync(["admin", "grant"], _cancellationToken);
        exitMissingArg.ShouldBe(1);

        var exitFirst = await CliAdminBootstrap.RunAsync(
            ["admin", "grant", "--email", "ADMIN@caroteka.test", $"--ConnectionStrings:Default={Database.ConnectionString}"],
            _cancellationToken);
        exitFirst.ShouldBe(0);

        var exitSecond = await CliAdminBootstrap.RunAsync(
            ["admin", "grant", "--email", "admin@caroteka.test", $"--ConnectionStrings:Default={Database.ConnectionString}"],
            _cancellationToken);
        exitSecond.ShouldBe(0);

        var (adminJwt, _, _) = await LoginAsync(client, "admin@caroteka.test");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminJwt);

        using var listResponse = await client.GetAsync("/api/v1/admin/users?search=admin", _cancellationToken);
        listResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync(_cancellationToken));
        var item = doc.RootElement.GetProperty("items")[0];
        item.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldContain("Admin");
    }

    [Fact]
    public async Task Admin_users_list_supports_paging_search_and_validates_query()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        await RegisterAsync(client, "root@caroteka.test", "RootAdmin");
        await RegisterAsync(client, "frodo@shire.test", "Frodo_1");
        await RegisterAsync(client, "sam@shire.test", "Samwise_1");
        (await CliAdminBootstrap.RunAsync(
            ["admin", "grant", "--email", "root@caroteka.test", $"--ConnectionStrings:Default={Database.ConnectionString}"],
            _cancellationToken)).ShouldBe(0);

        var (adminJwt, _, _) = await LoginAsync(client, "root@caroteka.test");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminJwt);

        using var invalidPageSize = await client.GetAsync("/api/v1/admin/users?pageSize=999", _cancellationToken);
        invalidPageSize.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var invalidSort = await client.GetAsync("/api/v1/admin/users?sortBy=passwordHash", _cancellationToken);
        invalidSort.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var filtered = await client.GetAsync("/api/v1/admin/users?search=shire&sortBy=email&pageSize=1&page=2", _cancellationToken);
        filtered.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await filtered.Content.ReadAsStringAsync(_cancellationToken));
        doc.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(2);
        doc.RootElement.GetProperty("items").GetArrayLength().ShouldBe(1);
        doc.RootElement.GetProperty("items")[0].GetProperty("userName").GetString().ShouldBe("Samwise_1");
    }

    [Fact]
    public async Task Grant_and_revoke_role_enforces_invariants_and_revokes_refresh_tokens()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        await RegisterAsync(client, "root@caroteka.test", "RootAdmin");
        var (_, targetRefresh, targetId) = await RegisterAsync(client, "dm@caroteka.test", "Master_1");
        (await CliAdminBootstrap.RunAsync(
            ["admin", "grant", "--email", "root@caroteka.test", $"--ConnectionStrings:Default={Database.ConnectionString}"],
            _cancellationToken)).ShouldBe(0);

        var (adminJwt, _, adminId) = await LoginAsync(client, "root@caroteka.test");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminJwt);

        // Unknown user returns 404; invalid role returns 422.
        (await client.PutAsync($"/api/v1/admin/users/{Guid.NewGuid()}/roles/DungeonMaster", null, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PutAsync($"/api/v1/admin/users/{targetId}/roles/Overlord", null, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // Grant DungeonMaster idempotently.
        (await client.PutAsync($"/api/v1/admin/users/{targetId}/roles/DungeonMaster", null, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PutAsync($"/api/v1/admin/users/{targetId}/roles/DungeonMaster", null, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        // Cannot remove Player role or self-remove Admin.
        (await client.DeleteAsync($"/api/v1/admin/users/{targetId}/roles/Player", _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await client.DeleteAsync($"/api/v1/admin/users/{adminId}/roles/Admin", _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // Revoking DungeonMaster immediately revokes target's active refresh tokens.
        using var revoked = await client.DeleteAsync($"/api/v1/admin/users/{targetId}/roles/DungeonMaster", _cancellationToken);
        revoked.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Idempotent second DELETE still returns 200.
        (await client.DeleteAsync($"/api/v1/admin/users/{targetId}/roles/DungeonMaster", _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        client.DefaultRequestHeaders.Authorization = null;
        (await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = targetRefresh }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Cannot_revoke_the_last_admin_role()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, _, onlyAdminId) = await RegisterAsync(client, "soleadmin@caroteka.test", "SoleAdmin");
        (await CliAdminBootstrap.RunAsync(
            ["admin", "grant", "--email", "soleadmin@caroteka.test", $"--ConnectionStrings:Default={Database.ConnectionString}"],
            _cancellationToken)).ShouldBe(0);

        await using var scope = factory.Services.CreateAsyncScope();
        var adminUsers = scope.ServiceProvider.GetRequiredService<AdminUsers>();

        var exception = await Should.ThrowAsync<DomainException>(() =>
            adminUsers.RevokeRoleAsync(Guid.NewGuid(), onlyAdminId, AppRoleNames.Admin, _cancellationToken));

        exception.Message.ShouldContain("last Admin");
    }

    private async Task<(string AccessToken, string RefreshToken, Guid UserId)> RegisterAsync(HttpClient client, string email, string userName)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName,
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        return (
            doc.RootElement.GetProperty("accessToken").GetString()!,
            ExtractCookieValue(response),
            doc.RootElement.GetProperty("userId").GetGuid());
    }

    private async Task<(string AccessToken, string RefreshToken, Guid UserId)> LoginAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "CorrectHorseBattery99!",
        }, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        return (
            doc.RootElement.GetProperty("accessToken").GetString()!,
            ExtractCookieValue(response),
            doc.RootElement.GetProperty("userId").GetGuid());
    }

    private static string ExtractCookieValue(HttpResponseMessage response)
    {
        var header = response.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith(RefreshCookieOptions.CookieName + "=", StringComparison.Ordinal));
        var prefix = RefreshCookieOptions.CookieName + "=";
        var end = header.IndexOf(';', StringComparison.Ordinal);
        return header[prefix.Length..(end < 0 ? header.Length : end)];
    }

    private static HttpClient CreateHttpsClient(CarotekaApiFactory factory) =>
        factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
}
