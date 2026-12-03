using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Npgsql;

namespace Caroteka.Tests.Integration.Identity;

// A credential change updates the users row and then revokes refresh tokens in the same transaction, while login and
// refresh lock that row before inserting a token. These tests hold one side open at the row lock and check that the
// race cannot leave a live refresh token behind, whichever side locks first.
public class SessionRevocationRaceTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string Password = "CorrectHorseBattery99!";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_racing_a_password_change_fails_and_leaves_no_live_refresh_token()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, _, userId) = await RegisterAsync(client, "frodo@shire.test", "Frodo");

        await using var change = await BeginCredentialChangeAsync(userId);

        var login = client.PostAsJsonAsync("/api/v1/auth/login", new { email = "frodo@shire.test", password = Password }, _cancellationToken);
        await WaitForBlockedBackendAsync();
        await CompleteCredentialChangeAsync(change, userId);

        using var response = await login;
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await LiveRefreshTokensAsync(userId)).ShouldBe(0);
    }

    [Fact]
    public async Task Refresh_racing_a_password_change_fails_and_leaves_no_live_refresh_token()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (refreshToken, _, userId) = await RegisterAsync(client, "sam@shire.test", "Samwise");

        await using var change = await BeginCredentialChangeAsync(userId);

        var refresh = client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken }, _cancellationToken);
        await WaitForBlockedBackendAsync();
        await CompleteCredentialChangeAsync(change, userId);

        using var response = await refresh;
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await LiveRefreshTokensAsync(userId)).ShouldBe(0);
    }

    [Theory]
    [InlineData("password")]
    [InlineData("email")]
    [InlineData("revoke-role")]
    public async Task Credential_writer_waiting_on_a_session_row_lock_revokes_the_token_that_session_inserts(string writer)
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, accessToken, userId) = await RegisterAsync(client, "merry@shire.test", "Meriadoc");

        using var request = writer switch
        {
            "password" => Authorized(
                new HttpRequestMessage(HttpMethod.Put, "/api/v1/users/me/password")
                {
                    Content = JsonContent.Create(new { currentPassword = Password, newPassword = "AnotherPassword99!" }),
                },
                accessToken),
            "email" => Authorized(
                new HttpRequestMessage(HttpMethod.Put, "/api/v1/users/me/email")
                {
                    Content = JsonContent.Create(new { newEmail = "meriadoc@shire.test", currentPassword = Password }),
                },
                accessToken),
            "revoke-role" => Authorized(
                new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/admin/users/{userId}/roles/DungeonMaster"),
                await GrantDungeonMasterAsync(client, userId)),
            _ => throw new ArgumentOutOfRangeException(nameof(writer)),
        };

        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var session = await connection.BeginTransactionAsync(_cancellationToken);
        await using (var lockRow = new NpgsqlCommand("SELECT id FROM users WHERE id = @id FOR SHARE", connection, session))
        {
            lockRow.Parameters.AddWithValue("id", userId);
            (await lockRow.ExecuteScalarAsync(_cancellationToken)).ShouldBe(userId);
        }

        var change = client.SendAsync(request, _cancellationToken);
        await WaitForBlockedBackendAsync();

        await using (var insert = new NpgsqlCommand(
            """
            INSERT INTO refresh_tokens (id, user_id, token_hash, family_id, created_at, expires_at, family_expires_at)
            VALUES (gen_random_uuid(), @id, md5(random()::text) || md5(random()::text), gen_random_uuid(), now(), now() + interval '1 day', now() + interval '1 day')
            """,
            connection,
            session))
        {
            insert.Parameters.AddWithValue("id", userId);
            await insert.ExecuteNonQueryAsync(_cancellationToken);
        }

        await session.CommitAsync(_cancellationToken);

        using var response = await change;
        response.IsSuccessStatusCode.ShouldBeTrue();
        (await LiveRefreshTokensAsync(userId)).ShouldBe(0);
    }

    // Returns an access token of a separate Admin who granted DungeonMaster to the target user.
    private async Task<string> GrantDungeonMasterAsync(HttpClient client, Guid targetUserId)
    {
        var (_, adminToken, _) = await RegisterAsync(client, "gandalf@istari.test", "Gandalf");
        (await CliAdminBootstrap.RunAsync(
            ["admin", "grant", "--email", "gandalf@istari.test", $"--ConnectionStrings:Default={Database.ConnectionString}"],
            _cancellationToken)).ShouldBe(0);

        using var grant = Authorized(new HttpRequestMessage(HttpMethod.Put, $"/api/v1/admin/users/{targetUserId}/roles/DungeonMaster"), adminToken);
        using var response = await client.SendAsync(grant, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return adminToken;
    }

    private static HttpRequestMessage Authorized(HttpRequestMessage request, string accessToken)
    {
        request.Headers.Authorization = new("Bearer", accessToken);
        return request;
    }

    // Mirrors ChangePassword: the users row is written first, the refresh token revoke follows before commit.
    private async Task<NpgsqlTransaction> BeginCredentialChangeAsync(Guid userId)
    {
        var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        var transaction = await connection.BeginTransactionAsync(_cancellationToken);
        await using var update = new NpgsqlCommand(
            "UPDATE users SET password_hash = @hash, security_stamp = gen_random_uuid() WHERE id = @id",
            connection,
            transaction);
        update.Parameters.AddWithValue("hash", PasswordHasher.FormatHashForTesting("AnotherPassword99!", memoryKiB: 1024, iterations: 1, parallelism: 1));
        update.Parameters.AddWithValue("id", userId);
        (await update.ExecuteNonQueryAsync(_cancellationToken)).ShouldBe(1);
        return transaction;
    }

    private async Task CompleteCredentialChangeAsync(NpgsqlTransaction transaction, Guid userId)
    {
        await using (var revoke = new NpgsqlCommand(
            "UPDATE refresh_tokens SET revoked_at = now(), revoked_reason = 'PasswordChanged' WHERE user_id = @id AND revoked_at IS NULL",
            transaction.Connection,
            transaction))
        {
            revoke.Parameters.AddWithValue("id", userId);
            await revoke.ExecuteNonQueryAsync(_cancellationToken);
        }

        var connection = transaction.Connection!;
        await transaction.CommitAsync(_cancellationToken);
        await connection.DisposeAsync();
    }

    private async Task<long> LiveRefreshTokensAsync(Guid userId)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM refresh_tokens WHERE user_id = @id AND revoked_at IS NULL", connection);
        command.Parameters.AddWithValue("id", userId);
        return (long)(await command.ExecuteScalarAsync(_cancellationToken))!;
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
                throw new TimeoutException("No backend blocked on the users row lock.");
            }

            await Task.Delay(25, _cancellationToken);
        }
    }

    private async Task<(string RefreshToken, string AccessToken, Guid UserId)> RegisterAsync(HttpClient client, string email, string userName)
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

        var prefix = RefreshCookieOptions.CookieName + "=";
        var header = response.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith(prefix, StringComparison.Ordinal));
        var end = header.IndexOf(';', StringComparison.Ordinal);
        return (
            header[prefix.Length..(end < 0 ? header.Length : end)],
            doc.RootElement.GetProperty("accessToken").GetString()!,
            doc.RootElement.GetProperty("userId").GetGuid());
    }

    private static HttpClient CreateHttpsClient(CarotekaApiFactory factory) =>
        factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
}
