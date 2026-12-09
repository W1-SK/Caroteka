using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Identity;

public class AuthRegisterLoginMeTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Register_creates_player_sets_secure_cookie_and_omits_refresh_token_from_body()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);

        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "Gandalf@MiddleEarth.Test",
            userName = "Gandalf_Grey",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        var body = await response.Content.ReadAsStringAsync(_cancellationToken);
        using var doc = JsonDocument.Parse(body);
        doc.RootElement.TryGetProperty("refreshToken", out _).ShouldBeFalse();
        var accessToken = doc.RootElement.GetProperty("accessToken").GetString()!;
        doc.RootElement.GetProperty("userName").GetString().ShouldBe("Gandalf_Grey");
        doc.RootElement.GetProperty("email").GetString().ShouldBe("Gandalf@MiddleEarth.Test");
        doc.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Player"]);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        jwt.Claims.ShouldContain(c => c.Type == JwtRegisteredClaimNames.Sub);
        jwt.Claims.ShouldContain(c => c.Type == JwtRegisteredClaimNames.UniqueName && c.Value == "Gandalf_Grey");
        jwt.Claims.ShouldContain(c => c.Type == "role" && c.Value == "Player");
        jwt.Claims.ShouldContain(c => c.Type == JwtRegisteredClaimNames.Jti);
        jwt.Claims.ShouldContain(c => c.Type == JwtRegisteredClaimNames.Iat);

        var setCookie = response.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith(RefreshCookieOptions.CookieName + "=", StringComparison.Ordinal));
        setCookie.ShouldContain("httponly", Case.Insensitive);
        setCookie.ShouldContain("secure", Case.Insensitive);
        setCookie.ShouldContain("samesite=strict", Case.Insensitive);
        setCookie.ShouldContain("path=/api/v1/auth", Case.Insensitive);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("//evil.example/a.png")]
    public async Task Register_rejects_unsafe_avatar_url_with_422_and_creates_no_user(string avatarUrl)
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);

        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "pippin@shire.test",
            userName = "Pippin",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
            avatarUrl,
        }, _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await ProblemJson.ReadAsync(response);
        problem.GetProperty("errors").TryGetProperty("avatarUrl", out _).ShouldBeTrue();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Api.Infrastructure.Persistence.ApplicationDbContext>();
        (await db.Users.AnyAsync(_cancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task Register_rejects_duplicate_normalized_email_or_username_with_409()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);

        await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "frodo@shire.test",
            userName = "Frodo_Baggins",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);

        using var dupEmail = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "FRODO@shire.test",
            userName = "OtherUser",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);
        dupEmail.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var dupName = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "other@shire.test",
            userName = "frodo_baggins",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);
        dupName.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Login_returns_tokens_and_me_returns_user_profile()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);

        await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "sam@shire.test",
            userName = "Samwise",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);

        using var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "SAM@shire.test",
            password = "CorrectHorseBattery99!",
        }, _cancellationToken);

        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var loginDoc = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync(_cancellationToken));
        var token = loginDoc.RootElement.GetProperty("accessToken").GetString()!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var meResponse = await client.GetAsync("/api/v1/auth/me", _cancellationToken);

        meResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var meDoc = JsonDocument.Parse(await meResponse.Content.ReadAsStringAsync(_cancellationToken));
        meDoc.RootElement.GetProperty("userName").GetString().ShouldBe("Samwise");
        meDoc.RootElement.GetProperty("email").GetString().ShouldBe("sam@shire.test");
        meDoc.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Player"]);
    }

    [Fact]
    public async Task Login_returns_identical_401_for_unknown_email_and_wrong_password()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);

        await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "merry@shire.test",
            userName = "Merry",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);

        using var unknown = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "nobody@shire.test",
            password = "CorrectHorseBattery99!",
        }, _cancellationToken);

        using var wrongPassword = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "merry@shire.test",
            password = "WrongPassword123!",
        }, _cancellationToken);

        unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var unknownProblem = await ProblemJson.ReadAsync(unknown);
        var wrongProblem = await ProblemJson.ReadAsync(wrongPassword);
        unknownProblem.GetProperty("detail").GetString().ShouldBe(wrongProblem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Login_rehashes_password_when_parameters_differ()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);

        await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "pippin@shire.test",
            userName = "Pippin",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Api.Infrastructure.Persistence.ApplicationDbContext>();
            var lowCostHash = PasswordHasher.FormatHashForTesting("CorrectHorseBattery99!", memoryKiB: 1024, iterations: 1, parallelism: 1);
            await db.Users
                .Where(u => u.NormalizedEmail == "pippin@shire.test")
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.PasswordHash, lowCostHash), _cancellationToken);
        }

        using var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "pippin@shire.test",
            password = "CorrectHorseBattery99!",
        }, _cancellationToken);
        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Api.Infrastructure.Persistence.ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<PasswordHasher>();
            var updatedHash = await db.Users
                .Where(u => u.NormalizedEmail == "pippin@shire.test")
                .Select(u => u.PasswordHash)
                .SingleAsync(_cancellationToken);
            hasher.NeedsRehash(updatedHash).ShouldBeFalse();
            updatedHash.ShouldStartWith("$argon2id$v=19$m=19456,t=2,p=1$");
        }
    }

    [Fact]
    public async Task Auth_rate_limit_applies_to_login()
    {
        using var factory = Database.CreateFactory().WithSetting("RateLimiting:Auth:PermitLimit", "2");
        using var client = CreateHttpsClient(factory);

        for (var i = 0; i < 2; i++)
        {
            using var attempt = await client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "nobody@shire.test",
                password = "WrongPassword123!",
            }, _cancellationToken);
            attempt.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var throttled = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "nobody@shire.test",
            password = "WrongPassword123!",
        }, _cancellationToken);
        throttled.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    private static HttpClient CreateHttpsClient(CarotekaApiFactory factory) =>
        factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
}
