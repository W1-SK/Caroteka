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

public class CharacterCollectionRulesTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string ItemA = "0194b6a0-0000-7000-8000-00000000000a";
    private const string ItemB = "0194b6a0-0000-7000-8000-00000000000b";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public static TheoryData<string, string, string, string> InvalidRequests => new()
    {
        {
            "PUT", "",
            """{ "name": "Thorin", "sheetData": {}, "inventory": {}, "spellbook": { "spellSlots": [ { "level": 1, "total": 2, "used": 3 } ] } }""",
            "spellbook.spellSlots[0].used"
        },
        {
            "PATCH", "/spells",
            """{ "spellSlots": [ { "level": 1, "total": 4, "used": 4 }, { "level": 2, "total": 0, "used": 1 } ] }""",
            "spellSlots[1].used"
        },
        {
            "PUT", "",
            $$"""{ "name": "Thorin", "sheetData": {}, "inventory": { "items": [ { "id": "{{ItemA}}", "name": "Rope" }, { "id": "{{ItemA}}", "name": "Torch" } ] }, "spellbook": {} }""",
            "inventory.items[1].id"
        },
        {
            "PATCH", "/inventory",
            $$"""{ "items": [ { "id": "{{ItemA}}", "name": "Rope" }, { "id": "{{ItemB}}", "name": "Torch" }, { "id": "{{ItemA}}", "name": "Axe" } ] }""",
            "items[2].id"
        },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Overused_spell_slots_and_duplicate_item_ids_are_rejected_with_422_at_the_offending_path(
        string method, string pathSuffix, string body, string expectedErrorKey)
    {
        using var factory = Database.CreateFactory();
        using var client = await CreateSignedInClientAsync(factory);
        var id = await CreateCharacterAsync(client);
        var before = await GetJsonAsync(client, $"/api/v1/characters/{id}");

        using var response = await SendJsonAsync(client, new HttpMethod(method), $"/api/v1/characters/{id}{pathSuffix}", body);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await ProblemJson.ReadAsync(response);
        var errors = problem.GetProperty("errors");
        errors.TryGetProperty(expectedErrorKey, out _).ShouldBeTrue(errors.ToString());
        errors.EnumerateObject().Count().ShouldBe(1);
        (await GetJsonAsync(client, $"/api/v1/characters/{id}")).ShouldBe(before);
    }

    [Fact]
    public async Task Fully_used_slots_distinct_ids_and_items_without_ids_are_accepted()
    {
        using var factory = Database.CreateFactory();
        using var client = await CreateSignedInClientAsync(factory);
        var id = await CreateCharacterAsync(client);

        using var response = await SendJsonAsync(client, HttpMethod.Put, $"/api/v1/characters/{id}", $$"""
            {
              "name": "Thorin", "sheetData": {},
              "inventory": { "items": [ { "id": "{{ItemA}}", "name": "Rope" }, { "id": "{{ItemB}}", "name": "Torch" }, { "name": "Axe" }, { "name": "Bread" } ] },
              "spellbook": { "spellSlots": [ { "level": 1, "total": 2, "used": 2 } ] }
            }
            """);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var dto = (await response.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken))!;
        dto.Inventory.Items.Select(item => item.Id).Distinct().Count().ShouldBe(4);
    }

    private async Task<HttpClient> CreateSignedInClientAsync(CarotekaApiFactory factory)
    {
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "thorin@caroteka.test",
            userName = "Thorin_1",
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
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
        return (await response.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken))!.Id;
    }

    private Task<HttpResponseMessage> SendJsonAsync(HttpClient client, HttpMethod method, string path, string body) =>
        client.SendAsync(
            new HttpRequestMessage(method, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") },
            _cancellationToken);

    private async Task<string> GetJsonAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(_cancellationToken);
    }
}
