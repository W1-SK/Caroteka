using System.Net;
using System.Net.Http.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Identity;

public class AuthLockoutAndCleanupTests(PostgresFixture database) : DatabaseTest(database)
{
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
}
