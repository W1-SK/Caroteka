using System.Net;
using System.Net.Http.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Caroteka.Tests.Integration.Identity;

public class AuthLockoutAndCleanupTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string Password = "CorrectHorseBattery99!";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Five_failed_logins_lock_account_with_same_401_and_success_resets_after_expiry()
    {
        using var factory = Database.CreateFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

        await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "aragorn@gondor.test",
            userName = "Strider",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);

        string? wrongPasswordDetail = null;
        for (var i = 0; i < 5; i++)
        {
            using var attempt = await client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "aragorn@gondor.test",
                password = "WrongPassword123!",
            }, _cancellationToken);
            attempt.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            wrongPasswordDetail = (await ProblemJson.ReadAsync(attempt)).GetProperty("detail").GetString();
        }

        // Valid password is still rejected with the exact same 401 while locked out.
        using var lockedAttempt = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "aragorn@gondor.test",
            password = "CorrectHorseBattery99!",
        }, _cancellationToken);
        lockedAttempt.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ProblemJson.ReadAsync(lockedAttempt)).GetProperty("detail").GetString().ShouldBe(wrongPasswordDetail);

        // Expire lockout in DB and verify login succeeds and clears counters.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Users
                .Where(u => u.NormalizedEmail == "aragorn@gondor.test")
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddSeconds(-5)), _cancellationToken);
        }

        using var recovered = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "aragorn@gondor.test",
            password = "CorrectHorseBattery99!",
        }, _cancellationToken);
        recovered.StatusCode.ShouldBe(HttpStatusCode.OK);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var user = await db.Users.SingleAsync(u => u.NormalizedEmail == "aragorn@gondor.test", _cancellationToken);
            user.FailedLoginCount.ShouldBe(0);
            user.LockoutEnd.ShouldBeNull();
        }
    }

    [Fact]
    public async Task Parallel_wrong_passwords_each_count_and_lock_the_account()
    {
        const int attempts = 10;
        using var factory = Database.CreateFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var userId = await RegisterAsync(client, "boromir@gondor.test", "Boromir");

        // Every attempt reads the counter before any of them writes: the writes queue behind this row lock.
        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(_cancellationToken);
            await using var blocker = await connection.BeginTransactionAsync(_cancellationToken);
            await using (var lockRow = new NpgsqlCommand("SELECT id FROM users WHERE id = @id FOR UPDATE", connection, blocker))
            {
                lockRow.Parameters.AddWithValue("id", userId);
                await lockRow.ExecuteNonQueryAsync(_cancellationToken);
            }

            var logins = Enumerable.Range(0, attempts)
                .Select(_ => LoginStatusAsync(client, "boromir@gondor.test", "WrongPassword123!"))
                .ToArray();
            await RowLockWaits.WaitForBlockedBackendsAsync(Database.ConnectionString, attempts, _cancellationToken);
            await blocker.CommitAsync(_cancellationToken);

            (await Task.WhenAll(logins)).ShouldAllBe(status => status == HttpStatusCode.Unauthorized);
        }

        var (failedCount, lockoutEnd) = await LockoutStateAsync(factory, userId);
        failedCount.ShouldBe(attempts);
        lockoutEnd.ShouldNotBeNull().ShouldBeGreaterThan(DateTimeOffset.UtcNow);

        (await LoginStatusAsync(client, "boromir@gondor.test", Password)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Correct_password_waiting_on_the_row_lock_is_rejected_when_a_lockout_commits_first()
    {
        using var factory = Database.CreateFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var userId = await RegisterAsync(client, "denethor@gondor.test", "Denethor");

        // Stands in for the last wrong password of a parallel burst: the login read the user before this lockout
        // committed and has already verified the password when it reaches the row lock.
        HttpStatusCode status;
        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(_cancellationToken);
            await using var burst = await connection.BeginTransactionAsync(_cancellationToken);
            await using (var lockAccount = new NpgsqlCommand(
                "UPDATE users SET failed_login_count = 5, lockout_end = now() + interval '15 minutes' WHERE id = @id", connection, burst))
            {
                lockAccount.Parameters.AddWithValue("id", userId);
                await lockAccount.ExecuteNonQueryAsync(_cancellationToken);
            }

            var login = LoginStatusAsync(client, "denethor@gondor.test", Password);
            await RowLockWaits.WaitForBlockedBackendsAsync(Database.ConnectionString, 1, _cancellationToken);
            await burst.CommitAsync(_cancellationToken);
            status = await login;
        }

        status.ShouldBe(HttpStatusCode.Unauthorized);
        var (failedCount, lockoutEnd) = await LockoutStateAsync(factory, userId);
        failedCount.ShouldBe(5);
        lockoutEnd.ShouldNotBeNull().ShouldBeGreaterThan(DateTimeOffset.UtcNow);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.RefreshTokens.CountAsync(token => token.UserId == userId, _cancellationToken)).ShouldBe(1);
        }
    }

    [Fact]
    public async Task Successful_login_clears_failures_that_committed_while_it_waited()
    {
        using var factory = Database.CreateFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var userId = await RegisterAsync(client, "theoden@rohan.test", "Theoden");

        HttpStatusCode status;
        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(_cancellationToken);
            await using var failures = await connection.BeginTransactionAsync(_cancellationToken);
            await using (var countFailures = new NpgsqlCommand("UPDATE users SET failed_login_count = 3 WHERE id = @id", connection, failures))
            {
                countFailures.Parameters.AddWithValue("id", userId);
                await countFailures.ExecuteNonQueryAsync(_cancellationToken);
            }

            var login = LoginStatusAsync(client, "theoden@rohan.test", Password);
            await RowLockWaits.WaitForBlockedBackendsAsync(Database.ConnectionString, 1, _cancellationToken);
            await failures.CommitAsync(_cancellationToken);
            status = await login;
        }

        status.ShouldBe(HttpStatusCode.OK);
        var (failedCount, lockoutEnd) = await LockoutStateAsync(factory, userId);
        failedCount.ShouldBe(0);
        lockoutEnd.ShouldBeNull();
    }

    [Fact]
    public async Task Successful_login_after_wrong_passwords_resets_the_counter()
    {
        using var factory = Database.CreateFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var userId = await RegisterAsync(client, "eomer@rohan.test", "Eomer");

        (await LoginStatusAsync(client, "eomer@rohan.test", "WrongPassword123!")).ShouldBe(HttpStatusCode.Unauthorized);
        (await LoginStatusAsync(client, "eomer@rohan.test", "WrongPassword123!")).ShouldBe(HttpStatusCode.Unauthorized);
        (await LockoutStateAsync(factory, userId)).FailedCount.ShouldBe(2);

        (await LoginStatusAsync(client, "eomer@rohan.test", Password)).ShouldBe(HttpStatusCode.OK);

        (await LockoutStateAsync(factory, userId)).ShouldBe((0, (DateTimeOffset?)null));
    }

    [Fact]
    public async Task Wrong_password_after_an_expired_lockout_restarts_the_count()
    {
        using var factory = Database.CreateFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var userId = await RegisterAsync(client, "faramir@gondor.test", "Faramir");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Users
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(u => u.FailedLoginCount, 7)
                        .SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddSeconds(-5)),
                    _cancellationToken);
        }

        (await LoginStatusAsync(client, "faramir@gondor.test", "WrongPassword123!")).ShouldBe(HttpStatusCode.Unauthorized);

        var (failedCount, lockoutEnd) = await LockoutStateAsync(factory, userId);
        failedCount.ShouldBe(1);
        lockoutEnd.ShouldBeNull();
    }

    [Fact]
    public async Task Cleanup_deletes_only_expired_tokens_and_keeps_revoked_unexpired_tokens()
    {
        using var factory = Database.CreateFactory();
        var now = DateTimeOffset.UtcNow;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var user = User.Create("theoden@rohan.test", "Theoden", "hash", now);
            var family = Guid.CreateVersion7();

            var expired = RefreshToken.Issue(user.Id, RefreshTokenCodec.Hash("expired"), family, now.AddDays(-10), now.AddDays(-1));
            var unexpiredRevoked = RefreshToken.Issue(user.Id, RefreshTokenCodec.Hash("revoked"), family, now.AddDays(-1), now.AddDays(5));
            var active = RefreshToken.Issue(user.Id, RefreshTokenCodec.Hash("active"), family, now, now.AddDays(7));

            db.Users.Add(user);
            db.RefreshTokens.AddRange(expired, unexpiredRevoked, active);
            await db.SaveChangesAsync(_cancellationToken);

            await db.RefreshTokens
                .Where(t => t.Id == unexpiredRevoked.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), _cancellationToken);
        }

        var cleanup = factory.Services.GetRequiredService<RefreshTokenCleanupService>();
        var deleted = await cleanup.CleanupExpiredAsync(_cancellationToken);

        deleted.ShouldBe(1);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var remainingHashes = await db.RefreshTokens.Select(t => t.TokenHash).ToListAsync(_cancellationToken);
            remainingHashes.ShouldContain(RefreshTokenCodec.Hash("revoked"));
            remainingHashes.ShouldContain(RefreshTokenCodec.Hash("active"));
            remainingHashes.ShouldNotContain(RefreshTokenCodec.Hash("expired"));
        }
    }

    private async Task<Guid> RegisterAsync(HttpClient client, string email, string userName)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName,
            password = Password,
            passwordConfirmation = Password,
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken))!.UserId;
    }

    private async Task<HttpStatusCode> LoginStatusAsync(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password }, _cancellationToken);
        return response.StatusCode;
    }

    private async Task<(int FailedCount, DateTimeOffset? LockoutEnd)> LockoutStateAsync(CarotekaApiFactory factory, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, _cancellationToken);
        return (user.FailedLoginCount, user.LockoutEnd);
    }
}
