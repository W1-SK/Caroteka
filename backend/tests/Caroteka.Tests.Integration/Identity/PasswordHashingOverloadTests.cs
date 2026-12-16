using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Caroteka.Api.Features.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Identity;

// The only hashing slot is held by the test, so every request that needs Argon2 waits out the 1 s queue timeout.
public class PasswordHashingOverloadTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string Password = "CorrectHorseBattery99!";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public static TheoryData<string> AnonymousRequests => new()
    {
        "login-unknown-user",
        "login-known-user",
        "register",
    };

    [Theory]
    [MemberData(nameof(AnonymousRequests))]
    public async Task Anonymous_hashing_request_returns_503_with_retry_after_when_no_slot_is_free(string scenario)
    {
        using var factory = CreateFactory();
        using var client = CreateHttpsClient(factory);
        await RegisterAsync(client, "frodo@shire.test", "Frodo");

        using (await factory.Services.GetRequiredService<PasswordHashingGate>().EnterAsync(_cancellationToken))
        {
            using var response = scenario switch
            {
                "login-unknown-user" => await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nobody@shire.test", password = Password }, _cancellationToken),
                "login-known-user" => await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "frodo@shire.test", password = Password }, _cancellationToken),
                _ => await client.PostAsJsonAsync("/api/v1/auth/register", RegisterBody("sam@shire.test", "Sam"), _cancellationToken),
            };

            await AssertOverloadedAsync(response);
        }
    }

    [Fact]
    public async Task Password_change_returns_503_with_retry_after_and_keeps_the_old_password()
    {
        using var factory = CreateFactory();
        using var client = CreateHttpsClient(factory);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await RegisterAsync(client, "frodo@shire.test", "Frodo"));

        using (await factory.Services.GetRequiredService<PasswordHashingGate>().EnterAsync(_cancellationToken))
        {
            using var response = await client.PutAsJsonAsync("/api/v1/users/me/password", new
            {
                currentPassword = Password,
                newPassword = "AnotherPassword99!",
            }, _cancellationToken);

            await AssertOverloadedAsync(response);
        }

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "frodo@shire.test", password = Password }, _cancellationToken);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task AssertOverloadedAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Headers.RetryAfter.ShouldNotBeNull().Delta.ShouldBe(PasswordHashingGate.RetryAfter);
        var problem = await ProblemJson.ReadAsync(response);
        problem.GetProperty("status").GetInt32().ShouldBe(503);
        problem.TryGetProperty("traceId", out _).ShouldBeTrue();
    }

    private CarotekaApiFactory CreateFactory() =>
        Database.CreateFactory()
            .WithSetting("Auth:PasswordHashing:MaxConcurrency", "1")
            .WithSetting("Auth:PasswordHashing:QueueTimeoutSeconds", "1");

    private static HttpClient CreateHttpsClient(CarotekaApiFactory factory) =>
        factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

    private static object RegisterBody(string email, string userName) =>
        new { email, userName, password = Password, passwordConfirmation = Password };

    private async Task<string> RegisterAsync(HttpClient client, string email, string userName)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", RegisterBody(email, userName), _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken))!.AccessToken;
    }
}
