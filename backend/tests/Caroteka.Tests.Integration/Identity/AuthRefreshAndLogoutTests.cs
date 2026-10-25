using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Identity;

public class AuthRefreshAndLogoutTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cookie_refresh_rotates_token_and_accepts_empty_body()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, cookie1) = await RegisterAsync(client, "arwen@rivendell.test", "Arwen");

        using var request = CreatePost("/api/v1/auth/refresh", cookie1, origin: CarotekaApiFactory.AllowedOrigin);
        using var response = await client.SendAsync(request, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cookie2 = ExtractCookieValue(response);
        cookie2.ShouldNotBe(cookie1);
    }

    [Theory]
    [InlineData(null, null, HttpStatusCode.Forbidden)]
    [InlineData("https://evil.example", null, HttpStatusCode.Forbidden)]
    [InlineData(null, "https://evil.example/page", HttpStatusCode.Forbidden)]
    [InlineData("null", null, HttpStatusCode.Forbidden)]
    [InlineData(CarotekaApiFactory.AllowedOrigin, null, HttpStatusCode.OK)]
    [InlineData(null, CarotekaApiFactory.AllowedOrigin + "/dashboard", HttpStatusCode.OK)]
    public async Task Cookie_refresh_enforces_origin_or_referer_against_cors_allowlist(
        string? origin,
        string? referer,
        HttpStatusCode expectedStatus)
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, cookie) = await RegisterAsync(client, "elrond@rivendell.test", "Elrond");

        using var request = CreatePost("/api/v1/auth/refresh", cookie, origin: origin, referer: referer);
        using var response = await client.SendAsync(request, _cancellationToken);

        response.StatusCode.ShouldBe(expectedStatus);
        if (expectedStatus == HttpStatusCode.Forbidden)
        {
            var problem = await ProblemJson.ReadAsync(response);
            problem.GetProperty("status").GetInt32().ShouldBe(403);
        }
    }

    [Fact]
    public async Task Cookie_logout_enforces_origin_check()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (jwt, cookie) = await RegisterAsync(client, "galadriel@lorien.test", "Galadriel");

        using var forbiddenRequest = CreatePost("/api/v1/auth/logout", cookie, origin: "https://evil.example");
        forbiddenRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        using var forbidden = await client.SendAsync(forbiddenRequest, _cancellationToken);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using var allowedRequest = CreatePost("/api/v1/auth/logout", cookie, origin: CarotekaApiFactory.AllowedOrigin);
        allowedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        using var allowed = await client.SendAsync(allowedRequest, _cancellationToken);
        allowed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Body_fallback_works_without_cookie_or_origin()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (jwt, cookie) = await RegisterAsync(client, "legolas@mirkwood.test", "Legolas");

        using var refreshResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = cookie },
            _cancellationToken);
        refreshResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rotated = ExtractCookieValue(refreshResponse);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        using var logoutResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/logout",
            new { refreshToken = rotated },
            _cancellationToken);
        logoutResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var afterLogout = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = rotated },
            _cancellationToken);
        afterLogout.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Reuse_of_rotated_token_revokes_entire_family()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, token1) = await RegisterAsync(client, "gimli@erebor.test", "Gimli");

        using var refresh1 = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token1 }, _cancellationToken);
        refresh1.StatusCode.ShouldBe(HttpStatusCode.OK);
        var token2 = ExtractCookieValue(refresh1);

        // Replaying token1 revokes token2 as well.
        using var replay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token1 }, _cancellationToken);
        replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var followUp = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token2 }, _cancellationToken);
        followUp.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Concurrent_refresh_allows_only_one_winner()
    {
        using var factory = Database.CreateFactory();
        using var client1 = CreateHttpsClient(factory);
        using var client2 = CreateHttpsClient(factory);
        var (_, token) = await RegisterAsync(client1, "boromir@gondor.test", "Boromir");

        var call1 = client1.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token }, _cancellationToken);
        var call2 = client2.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token }, _cancellationToken);
        var responses = await Task.WhenAll(call1, call2);

        try
        {
            var statuses = responses.Select(r => r.StatusCode).OrderBy(s => s).ToArray();
            statuses.ShouldBe([HttpStatusCode.OK, HttpStatusCode.Unauthorized]);
        }
        finally
        {
            foreach (var r in responses)
            {
                r.Dispose();
            }
        }
    }

    [Fact]
    public async Task Family_absolute_30_day_cap_survives_cleanup_of_expired_root_token()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (_, token1) = await RegisterAsync(client, "faramir@gondor.test", "Faramir");

        using var refresh1 = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token1 }, _cancellationToken);
        refresh1.StatusCode.ShouldBe(HttpStatusCode.OK);
        var token2 = ExtractCookieValue(refresh1);

        // Expire token1 and delete it via cleanup so only token2 remains in the family.
        DateTimeOffset originalFamilyExpiry;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            originalFamilyExpiry = await db.RefreshTokens
                .Where(t => t.TokenHash == RefreshTokenCodec.Hash(token1))
                .Select(t => t.FamilyExpiresAt)
                .SingleAsync(_cancellationToken);
            await db.RefreshTokens
                .Where(t => t.TokenHash == RefreshTokenCodec.Hash(token1))
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.ExpiresAt, DateTimeOffset.UtcNow.AddDays(-1)), _cancellationToken);
        }

        (await factory.Services.GetRequiredService<RefreshTokenCleanupService>().CleanupExpiredAsync(_cancellationToken)).ShouldBe(1);

        // Next rotation still keeps the original family_expires_at and caps token3's expiry to it.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var token2Row = await db.RefreshTokens.SingleAsync(t => t.TokenHash == RefreshTokenCodec.Hash(token2), _cancellationToken);
            token2Row.FamilyExpiresAt.ShouldBe(originalFamilyExpiry);

            var nearCap = DateTimeOffset.UtcNow.AddDays(2);
            await db.RefreshTokens
                .Where(t => t.Id == token2Row.Id)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(t => t.FamilyExpiresAt, nearCap)
                    .SetProperty(t => t.ExpiresAt, nearCap), _cancellationToken);
        }

        using var refresh2 = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token2 }, _cancellationToken);
        refresh2.StatusCode.ShouldBe(HttpStatusCode.OK);
        var token3 = ExtractCookieValue(refresh2);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var token3Row = await db.RefreshTokens.SingleAsync(t => t.TokenHash == RefreshTokenCodec.Hash(token3), _cancellationToken);
            (token3Row.ExpiresAt <= token3Row.FamilyExpiresAt).ShouldBeTrue();

            var past = DateTimeOffset.UtcNow.AddSeconds(-5);
            await db.RefreshTokens
                .Where(t => t.Id == token3Row.Id)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(t => t.FamilyExpiresAt, past)
                    .SetProperty(t => t.ExpiresAt, past), _cancellationToken);
        }

        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token3 }, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_is_idempotent_and_cannot_revoke_another_users_token()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (jwtA, _) = await RegisterAsync(client, "usera@caroteka.test", "UserA");
        var (_, tokenB) = await RegisterAsync(client, "userb@caroteka.test", "UserB");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwtA);
        using var logoutAttempt = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = tokenB }, _cancellationToken);
        logoutAttempt.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // User B's token must still be valid.
        using var refreshB = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = tokenB }, _cancellationToken);
        refreshB.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Second logout with no token is still idempotent and clears the cookie.
        using var secondLogout = await client.PostAsJsonAsync("/api/v1/auth/logout", new { }, _cancellationToken);
        secondLogout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var setCookie = secondLogout.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith(RefreshCookieOptions.CookieName + "=", StringComparison.Ordinal));
        setCookie.ShouldContain("expires=Thu, 01 Jan 1970", Case.Insensitive);
    }

    private async Task<(string AccessToken, string RefreshToken)> RegisterAsync(HttpClient client, string email, string userName)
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
        return (doc.RootElement.GetProperty("accessToken").GetString()!, ExtractCookieValue(response));
    }

    private static HttpRequestMessage CreatePost(string path, string cookieValue, string? origin = null, string? referer = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Cookie", $"{RefreshCookieOptions.CookieName}={cookieValue}");
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        if (referer is not null)
        {
            request.Headers.Add("Referer", referer);
        }

        return request;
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
