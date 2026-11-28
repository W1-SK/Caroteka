using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace Caroteka.Tests.Integration.Identity;

public class SecurityStampTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string Password = "CorrectHorseBattery99!";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Revoked_admin_cannot_use_old_token_to_regrant_admin_or_demote_other_admins()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, rootId) = await RegisterAsync(client, "root@caroteka.test", "RootAdmin");
        var (_, rogueId) = await RegisterAsync(client, "rogue@caroteka.test", "RogueAdmin");
        var (_, loyalId) = await RegisterAsync(client, "loyal@caroteka.test", "LoyalAdmin");
        await BootstrapAdminAsync("root@caroteka.test");
        var rootJwt = await LoginAsync(client, "root@caroteka.test");

        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/users/{rogueId}/roles/Admin", rootJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/users/{loyalId}/roles/Admin", rootJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var rogueJwt = await LoginAsync(client, "rogue@caroteka.test");
        (await SendAsync(client, HttpMethod.Get, "/api/v1/admin/users", rogueJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/users/{rogueId}/roles/Admin", rootJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);

        using (var regrant = await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/users/{rogueId}/roles/Admin", rogueJwt))
        {
            regrant.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await ProblemJson.ReadAsync(regrant)).GetProperty("status").GetInt32().ShouldBe(401);
        }

        (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/users/{loyalId}/roles/Admin", rogueJwt)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/users/{rootId}/roles/Admin", rogueJwt)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await RolesAsync(factory, rogueId)).ShouldBe([AppRole.Player]);
        (await RolesAsync(factory, loyalId)).ShouldContain(AppRole.Admin);
        (await RolesAsync(factory, rootId)).ShouldContain(AppRole.Admin);

        // A fresh login works and reflects the reduced role set.
        var reloginJwt = await LoginAsync(client, "rogue@caroteka.test");
        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", reloginJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(client, HttpMethod.Get, "/api/v1/admin/users", reloginJwt)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Role_claims_follow_the_database_even_when_the_stamp_is_unchanged()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, adminId) = await RegisterAsync(client, "admin@caroteka.test", "AdminUser");
        var (playerJwt, playerId) = await RegisterAsync(client, "player@caroteka.test", "Player_1");
        await BootstrapAdminAsync("admin@caroteka.test");
        var adminJwt = await LoginAsync(client, "admin@caroteka.test");

        (await SendAsync(client, HttpMethod.Get, "/api/v1/admin/users", playerJwt)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await ExecuteSqlAsync($"DELETE FROM user_roles WHERE user_id = '{adminId}' AND role = 'Admin'");
        await ExecuteSqlAsync($"INSERT INTO user_roles (user_id, role) VALUES ('{playerId}', 'Admin')");

        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", adminJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(client, HttpMethod.Get, "/api/v1/admin/users", adminJwt)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/users/{adminId}/roles/Admin", adminJwt)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(client, HttpMethod.Get, "/api/v1/admin/users", playerJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Password_change_invalidates_every_issued_access_token()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (firstJwt, _) = await RegisterAsync(client, "aragorn@caroteka.test", "Aragorn_1");
        var secondJwt = await LoginAsync(client, "aragorn@caroteka.test");

        using (var changed = await SendAsync(client, HttpMethod.Put, "/api/v1/users/me/password", firstJwt, new
        {
            currentPassword = Password,
            newPassword = "NewStrongPassword99!",
        }))
        {
            changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", firstJwt)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", secondJwt)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var freshJwt = await LoginAsync(client, "aragorn@caroteka.test", "NewStrongPassword99!");
        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", freshJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Email_change_invalidates_every_issued_access_token()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (firstJwt, _) = await RegisterAsync(client, "bilbo@caroteka.test", "Bilbo_1");
        var secondJwt = await LoginAsync(client, "bilbo@caroteka.test");

        using (var changed = await SendAsync(client, HttpMethod.Put, "/api/v1/users/me/email", firstJwt, new
        {
            newEmail = "bilbo.new@caroteka.test",
            currentPassword = Password,
        }))
        {
            changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", firstJwt)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", secondJwt)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var freshJwt = await LoginAsync(client, "bilbo.new@caroteka.test");
        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", freshJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_rehash_keeps_other_sessions_signed_in()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (registerJwt, userId) = await RegisterAsync(client, "pippin@shire.test", "Pippin");
        var stampBefore = await StampAsync(factory, userId);

        var lowCostHash = PasswordHasher.FormatHashForTesting(Password, memoryKiB: 1024, iterations: 1, parallelism: 1);
        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(_cancellationToken);
            await using var command = new NpgsqlCommand("UPDATE users SET password_hash = @hash WHERE id = @id", connection);
            command.Parameters.AddWithValue("hash", lowCostHash);
            command.Parameters.AddWithValue("id", userId);
            (await command.ExecuteNonQueryAsync(_cancellationToken)).ShouldBe(1);
        }

        var loginJwt = await LoginAsync(client, "pippin@shire.test");

        (await PasswordHashAsync(factory, userId)).ShouldNotBe(lowCostHash);
        (await StampAsync(factory, userId)).ShouldBe(stampBefore);
        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", registerJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", loginJwt)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Issued_tokens_carry_the_current_security_stamp()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (jwt, userId) = await RegisterAsync(client, "merry@shire.test", "Merry");

        var claim = new JwtSecurityTokenHandler().ReadJwtToken(jwt).Claims.Single(c => c.Type == "sstamp");
        Guid.Parse(claim.Value).ShouldBe(await StampAsync(factory, userId));
    }

    [Fact]
    public async Task Signed_tokens_without_a_matching_stamp_or_user_are_rejected()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, userId) = await RegisterAsync(client, "sam@shire.test", "Samwise");
        var stamp = await StampAsync(factory, userId);

        (await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", ForgeToken(userId, stamp.ToString("D")))).StatusCode.ShouldBe(HttpStatusCode.OK);

        foreach (var token in new[]
        {
            ForgeToken(userId, stamp: null),
            ForgeToken(userId, "not-a-guid"),
            ForgeToken(userId, Guid.NewGuid().ToString("D")),
            ForgeToken(Guid.NewGuid(), stamp.ToString("D")),
        })
        {
            using var response = await SendAsync(client, HttpMethod.Get, "/api/v1/auth/me", token);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await ProblemJson.ReadAsync(response)).GetProperty("status").GetInt32().ShouldBe(401);
        }
    }

    private async Task ExecuteSqlAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(_cancellationToken);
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

    private async Task<Guid> StampAsync(CarotekaApiFactory factory, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Users.AsNoTracking().Where(user => user.Id == userId).Select(user => user.SecurityStamp).SingleAsync(_cancellationToken);
    }

    private async Task<string> PasswordHashAsync(CarotekaApiFactory factory, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Users.AsNoTracking().Where(user => user.Id == userId).Select(user => user.PasswordHash).SingleAsync(_cancellationToken);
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

    private async Task<string> LoginAsync(HttpClient client, string email, string password = Password)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password }, _cancellationToken);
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

    private static string ForgeToken(Guid userId, string? stamp)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("integration-test-secret-0123456789abcdef"));
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString("D")),
            new(JwtRegisteredClaimNames.UniqueName, "forged"),
            new("role", "Admin"),
        };

        if (stamp is not null)
        {
            claims.Add(new Claim("sstamp", stamp));
        }

        var token = new JwtSecurityToken(
            issuer: "caroteka-tests",
            audience: "caroteka-tests",
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static HttpClient CreateHttpsClient(CarotekaApiFactory factory) =>
        factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
}
