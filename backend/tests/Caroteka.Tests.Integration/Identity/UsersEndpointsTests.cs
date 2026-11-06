using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Identity;

public class UsersEndpointsTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Get_and_put_me_updates_username_and_rejects_duplicates()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (jwtA, _) = await RegisterAsync(client, "alice@caroteka.test", "Alice_1");
        await RegisterAsync(client, "bob@caroteka.test", "Bob_1");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwtA);

        using var get = await client.GetAsync("/api/v1/users/me", _cancellationToken);
        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonDocument.ParseAsync(await get.Content.ReadAsStreamAsync(_cancellationToken), cancellationToken: _cancellationToken))
            .RootElement.GetProperty("userName").GetString().ShouldBe("Alice_1");

        using var conflict = await client.PutAsJsonAsync("/api/v1/users/me", new { userName = "bob_1" }, _cancellationToken);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var updated = await client.PutAsJsonAsync("/api/v1/users/me", new { userName = "Alice_Renamed" }, _cancellationToken);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonDocument.ParseAsync(await updated.Content.ReadAsStreamAsync(_cancellationToken), cancellationToken: _cancellationToken))
            .RootElement.GetProperty("userName").GetString().ShouldBe("Alice_Renamed");
    }

    [Fact]
    public async Task Change_password_requires_current_password_and_revokes_all_active_refresh_tokens()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (jwt, refresh1) = await RegisterAsync(client, "aragorn@caroteka.test", "Aragorn_1");

        using var login2 = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "aragorn@caroteka.test",
            password = "CorrectHorseBattery99!",
        }, _cancellationToken);
        var refresh2 = ExtractCookieValue(login2);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        using var wrongCurrent = await client.PutAsJsonAsync("/api/v1/users/me/password", new
        {
            currentPassword = "WrongPassword123!",
            newPassword = "NewStrongPassword99!",
        }, _cancellationToken);
        wrongCurrent.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var samePassword = await client.PutAsJsonAsync("/api/v1/users/me/password", new
        {
            currentPassword = "CorrectHorseBattery99!",
            newPassword = "CorrectHorseBattery99!",
        }, _cancellationToken);
        samePassword.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var changed = await client.PutAsJsonAsync("/api/v1/users/me/password", new
        {
            currentPassword = "CorrectHorseBattery99!",
            newPassword = "NewStrongPassword99!",
        }, _cancellationToken);
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        client.DefaultRequestHeaders.Authorization = null;

        // Both active refresh tokens must be revoked.
        (await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = refresh1 }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = refresh2 }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Login works with the new password and rejects the old one.
        (await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "aragorn@caroteka.test",
            password = "CorrectHorseBattery99!",
        }, _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "aragorn@caroteka.test",
            password = "NewStrongPassword99!",
        }, _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Change_email_validates_password_checks_uniqueness_and_updates_email()
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        var (jwt, refresh) = await RegisterAsync(client, "bilbo@caroteka.test", "Bilbo_1");
        await RegisterAsync(client, "taken@caroteka.test", "Taken_1");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        using var wrongPassword = await client.PutAsJsonAsync("/api/v1/users/me/email", new
        {
            newEmail = "bilbo.new@caroteka.test",
            currentPassword = "WrongPassword123!",
        }, _cancellationToken);
        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var duplicate = await client.PutAsJsonAsync("/api/v1/users/me/email", new
        {
            newEmail = "TAKEN@caroteka.test",
            currentPassword = "CorrectHorseBattery99!",
        }, _cancellationToken);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var updated = await client.PutAsJsonAsync("/api/v1/users/me/email", new
        {
            newEmail = "Bilbo.New@Caroteka.Test",
            currentPassword = "CorrectHorseBattery99!",
        }, _cancellationToken);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonDocument.ParseAsync(await updated.Content.ReadAsStreamAsync(_cancellationToken), cancellationToken: _cancellationToken))
            .RootElement.GetProperty("email").GetString().ShouldBe("Bilbo.New@Caroteka.Test");

        client.DefaultRequestHeaders.Authorization = null;
        (await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = refresh }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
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
