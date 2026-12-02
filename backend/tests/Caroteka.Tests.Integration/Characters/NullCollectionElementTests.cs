using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Caroteka.Api.Features.Characters;
using Caroteka.Api.Features.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Characters;

// FluentValidation skips null elements in RuleForEach(...).ChildRules(...), so without an explicit NotNull a JSON null
// inside these collections reached the mapping code and failed with a 500.
public class NullCollectionElementTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string EmptySheet = """{ "name": "Thorin", "sheetData": {}, "inventory": {}, "spellbook": {} }""";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public static TheoryData<string, string, string, string> NullElementRequests => new()
    {
        { "PUT", "", """{ "name": "Thorin", "sheetData": { "skills": [null] }, "inventory": {}, "spellbook": {} }""", "sheetData.skills[0]" },
        { "PUT", "", """{ "name": "Thorin", "sheetData": { "savingThrows": [null] }, "inventory": {}, "spellbook": {} }""", "sheetData.savingThrows[0]" },
        { "PUT", "", """{ "name": "Thorin", "sheetData": { "features": [null] }, "inventory": {}, "spellbook": {} }""", "sheetData.features[0]" },
        { "PUT", "", """{ "name": "Thorin", "sheetData": { "activeConditions": [null] }, "inventory": {}, "spellbook": {} }""", "sheetData.activeConditions[0]" },
        { "PUT", "", """{ "name": "Thorin", "sheetData": { "attacks": [null] }, "inventory": {}, "spellbook": {} }""", "sheetData.attacks[0]" },
        { "PUT", "", """{ "name": "Thorin", "sheetData": {}, "inventory": { "items": [null] }, "spellbook": {} }""", "inventory.items[0]" },
        { "PUT", "", """{ "name": "Thorin", "sheetData": {}, "inventory": {}, "spellbook": { "spells": [null] } }""", "spellbook.spells[0]" },
        { "PUT", "", """{ "name": "Thorin", "sheetData": {}, "inventory": {}, "spellbook": { "spellSlots": [null] } }""", "spellbook.spellSlots[0]" },
        { "PATCH", "/inventory", """{ "items": [null] }""", "items[0]" },
        { "PATCH", "/spells", """{ "spells": [null] }""", "spells[0]" },
        { "PATCH", "/spells", """{ "spellSlots": [null] }""", "spellSlots[0]" },
    };

    [Theory]
    [MemberData(nameof(NullElementRequests))]
    public async Task Null_collection_element_is_rejected_with_422_and_nothing_is_written(
        string method, string pathSuffix, string body, string expectedErrorKey)
    {
        using var factory = Database.CreateFactory();
        using var client = CreateHttpsClient(factory);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await RegisterAsync(client));
        var id = await CreateCharacterAsync(client);

        // An accepted empty update first, so the snapshot below is the state a successful PUT would leave behind.
        using (var baseline = await SendJsonAsync(client, HttpMethod.Put, $"/api/v1/characters/{id}", EmptySheet))
        {
            baseline.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var before = await GetCharacterJsonAsync(client, id);

        using var response = await SendJsonAsync(client, new HttpMethod(method), $"/api/v1/characters/{id}{pathSuffix}", body);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        problem.RootElement.GetProperty("errors").TryGetProperty(expectedErrorKey, out _).ShouldBeTrue();

        (await GetCharacterJsonAsync(client, id)).ShouldBe(before);
    }

    private Task<HttpResponseMessage> SendJsonAsync(HttpClient client, HttpMethod method, string path, string body) =>
        client.SendAsync(
            new HttpRequestMessage(method, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") },
            _cancellationToken);

    private async Task<string> GetCharacterJsonAsync(HttpClient client, Guid id)
    {
        using var response = await client.GetAsync($"/api/v1/characters/{id}", _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(_cancellationToken);
    }

    private async Task<string> RegisterAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "thorin@caroteka.test",
            userName = "Thorin_1",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken);
        return auth!.AccessToken;
    }

    private async Task<Guid> CreateCharacterAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/characters", new
        {
            name = "Thorin",
            className = "Fighter",
            raceName = "Dwarf",
            abilityScores = new { strength = 16, dexterity = 12, constitution = 16, intelligence = 10, wisdom = 10, charisma = 8 },
            maxHitPoints = 13,
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var dto = await response.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        return dto!.Id;
    }

    private static HttpClient CreateHttpsClient(CarotekaApiFactory factory) =>
        factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });
}
