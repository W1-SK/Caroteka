using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Caroteka.Api.Features.Characters;
using Caroteka.Api.Features.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Security;

// TestServer has no IHttpMaxRequestBodySizeFeature, so neither the Kestrel limit nor [RequestSizeLimit] is enforced there.
// These tests run the app on a real Kestrel listener to exercise the limits the production server applies.
public class RequestBodyLimitTests(PostgresFixture database) : DatabaseTest(database)
{
    private const int OneMegabyte = 1_048_576;

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Anonymous_endpoint_rejects_body_over_global_limit_with_413_problem()
    {
        using var factory = CreateKestrelFactory();
        using var client = CreateClient(factory);

        var body = $$"""{ "email": "{{new string('a', OneMegabyte)}}@caroteka.test", "password": "x" }""";
        using var response = await client.PostAsync("/api/v1/auth/login", Json(body), _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        var problem = await ProblemJson.ReadAsync(response);
        problem.GetProperty("status").GetInt32().ShouldBe(413);
        problem.TryGetProperty("traceId", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Configured_global_limit_is_applied_by_kestrel()
    {
        using var factory = CreateKestrelFactory(maxBodyBytes: 4096);
        using var client = CreateClient(factory);

        var body = $$"""{ "email": "{{new string('a', 5000)}}@caroteka.test", "password": "x" }""";
        using var response = await client.PostAsync("/api/v1/auth/login", Json(body), _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task Character_update_keeps_its_stricter_512_kb_limit()
    {
        using var factory = CreateKestrelFactory();
        using var client = CreateClient(factory);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await RegisterAsync(client));
        var id = await CreateCharacterAsync(client);

        var notes = new string('n', 600 * 1024);
        var body = $$"""{ "name": "Thorin", "sheetData": { "notes": "{{notes}}" }, "inventory": {}, "spellbook": {} }""";
        using var response = await client.PutAsync($"/api/v1/characters/{id}", Json(body), _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await ProblemJson.ReadAsync(response)).GetProperty("status").GetInt32().ShouldBe(413);
    }

    [Fact]
    public async Task Request_within_the_limit_is_processed()
    {
        using var factory = CreateKestrelFactory();
        using var client = CreateClient(factory);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await RegisterAsync(client));
        var id = await CreateCharacterAsync(client);

        using var response = await client.PutAsync(
            $"/api/v1/characters/{id}",
            Json("""{ "name": "Thorin", "sheetData": { "notes": "Short notes." }, "inventory": {}, "spellbook": {} }"""),
            _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private CarotekaApiFactory CreateKestrelFactory(long? maxBodyBytes = null)
    {
        var factory = Database.CreateFactory();
        if (maxBodyBytes is not null)
        {
            factory.WithSetting("RequestLimits:MaxRequestBodyBytes", maxBodyBytes.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        factory.UseKestrel(0);
        factory.StartServer();
        return factory;
    }

    // Kestrel listens on 127.0.0.1, while host filtering only allows the configured AllowedHosts entry.
    private static HttpClient CreateClient(CarotekaApiFactory factory)
    {
        var client = factory.CreateClient();
        client.BaseAddress = new UriBuilder(client.BaseAddress!) { Host = "localhost" }.Uri;
        return client;
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private async Task<string> RegisterAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "limits@caroteka.test",
            userName = "Limits",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken))!.AccessToken;
    }

    private async Task<Guid> CreateCharacterAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/characters", new
        {
            name = "Thorin",
            className = "Fighter",
            raceName = "Dwarf",
            abilityScores = new { strength = 14, dexterity = 12, constitution = 14, intelligence = 10, wisdom = 10, charisma = 10 },
            maxHitPoints = 12,
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken))!.Id;
    }
}
