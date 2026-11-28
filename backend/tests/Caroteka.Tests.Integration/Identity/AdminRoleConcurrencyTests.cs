using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Caroteka.Tests.Integration.Identity;

public class AdminRoleConcurrencyTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string Password = "CorrectHorseBattery99!";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Concurrent_duplicate_grant_returns_200()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        await RegisterAsync(client, "admin@caroteka.test", "AdminUser");
        var (_, targetId) = await RegisterAsync(client, "dm@caroteka.test", "Master_1");
        await BootstrapAdminAsync("admin@caroteka.test");
        var adminJwt = await LoginAsync(client, "admin@caroteka.test");

        // Hold an uncommitted insert of the same role so the API's insert blocks on the primary key and then fails
        // with a unique violation once this transaction commits.
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(_cancellationToken);
        await using (var insert = new NpgsqlCommand($"INSERT INTO user_roles (user_id, role) VALUES ('{targetId}', 'DungeonMaster')", connection, transaction))
        {
            await insert.ExecuteNonQueryAsync(_cancellationToken);
        }

        var grant = SendAsync(client, HttpMethod.Put, $"/api/v1/admin/users/{targetId}/roles/DungeonMaster", adminJwt);
        await WaitForBlockedBackendAsync();
        await transaction.CommitAsync(_cancellationToken);

        using var response = await grant;
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        doc.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["DungeonMaster", "Player"]);

        var parallel = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            SendAsync(client, HttpMethod.Put, $"/api/v1/admin/users/{targetId}/roles/Admin", adminJwt)));
        foreach (var parallelResponse in parallel)
        {
            parallelResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
            parallelResponse.Dispose();
        }

        (await RolesAsync(factory, targetId)).ShouldBe([AppRole.Admin, AppRole.DungeonMaster, AppRole.Player], ignoreOrder: true);
    }

    [Fact]
    public async Task Admins_revoking_each_other_concurrently_leave_one_admin()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, firstId) = await RegisterAsync(client, "first@caroteka.test", "FirstAdmin");
        var (_, secondId) = await RegisterAsync(client, "second@caroteka.test", "SecondAdmin");
        await BootstrapAdminAsync("first@caroteka.test");
        await BootstrapAdminAsync("second@caroteka.test");

        var outcomes = await Task.WhenAll(
            RevokeInOwnScopeAsync(factory, firstId, secondId),
            RevokeInOwnScopeAsync(factory, secondId, firstId));

        outcomes.Count(outcome => outcome is null).ShouldBe(1);
        outcomes.Count(outcome => outcome is ForbiddenException).ShouldBe(1);

        var remaining = (await RolesAsync(factory, firstId)).Contains(AppRole.Admin)
            ^ (await RolesAsync(factory, secondId)).Contains(AppRole.Admin);
        remaining.ShouldBeTrue();
    }

    [Fact]
    public async Task Caller_without_admin_in_the_database_is_forbidden()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, adminId) = await RegisterAsync(client, "admin@caroteka.test", "AdminUser");
        var (_, playerId) = await RegisterAsync(client, "player@caroteka.test", "Player_1");
        await BootstrapAdminAsync("admin@caroteka.test");

        // Simulates a caller whose Admin role was revoked after the token was validated for this request.
        await using var scope = factory.Services.CreateAsyncScope();
        var adminUsers = scope.ServiceProvider.GetRequiredService<AdminUsers>();

        await Should.ThrowAsync<ForbiddenException>(() =>
            adminUsers.GrantRoleAsync(playerId, playerId, AppRoleNames.Admin, _cancellationToken));
        await Should.ThrowAsync<ForbiddenException>(() =>
            adminUsers.RevokeRoleAsync(playerId, adminId, AppRoleNames.Admin, _cancellationToken));
        await Should.ThrowAsync<ForbiddenException>(() =>
            adminUsers.RevokeRoleAsync(playerId, adminId, AppRoleNames.DungeonMaster, _cancellationToken));

        (await RolesAsync(factory, playerId)).ShouldBe([AppRole.Player]);
        (await RolesAsync(factory, adminId)).ShouldContain(AppRole.Admin);
    }

    private async Task<Exception?> RevokeInOwnScopeAsync(CarotekaApiFactory factory, Guid callerId, Guid targetId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var adminUsers = scope.ServiceProvider.GetRequiredService<AdminUsers>();
        try
        {
            await adminUsers.RevokeRoleAsync(callerId, targetId, AppRoleNames.Admin, _cancellationToken);
            return null;
        }
        catch (Exception exception) when (exception is ForbiddenException or DomainException)
        {
            return exception;
        }
    }

    private async Task WaitForBlockedBackendAsync()
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'",
            connection);

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((long)(await command.ExecuteScalarAsync(_cancellationToken))! == 0)
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("The grant request never blocked on the pending role insert.");
            }

            await Task.Delay(25, _cancellationToken);
        }
    }

    private async Task BootstrapAdminAsync(string email) =>
        (await CliAdminBootstrap.RunAsync(
            ["admin", "grant", "--email", email, $"--ConnectionStrings:Default={Database.ConnectionString}"],
            _cancellationToken)).ShouldBe(0);

    private async Task<List<AppRole>> RolesAsync(CarotekaApiFactory factory, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.UserRoles.AsNoTracking()
            .Where(assignment => assignment.UserId == userId)
            .Select(assignment => assignment.Role)
            .OrderBy(role => role)
            .ToListAsync(_cancellationToken);
    }

    private async Task<(string AccessToken, Guid UserId)> RegisterAsync(HttpClient client, string email, string userName)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName,
            password = Password,
            passwordConfirmation = Password,
        }, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        return (doc.RootElement.GetProperty("accessToken").GetString()!, doc.RootElement.GetProperty("userId").GetGuid());
    }

    private async Task<string> LoginAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        return doc.RootElement.GetProperty("accessToken").GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string uri, string jwt, object? body = null)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request, _cancellationToken);
    }

    private static HttpClient CreateHttpsClient(CarotekaApiFactory factory) =>
        factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
}
