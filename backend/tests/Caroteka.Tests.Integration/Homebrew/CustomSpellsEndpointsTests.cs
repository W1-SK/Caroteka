using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Tests.Integration.Compendium;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Npgsql;

namespace Caroteka.Tests.Integration.Homebrew;

// Runs with the SRD lock on, as a public deployment does: homebrew must keep working there for its owner
// while every public compendium endpoint stays restricted to official SRD content.
public class CustomSpellsEndpointsTests(PostgresFixture database) : CompendiumApiTest(database)
{
    private const string Route = "/api/v1/homebrew/spells";

    protected override CarotekaApiFactory Configure(CarotekaApiFactory factory) => factory.WithSetting("Compendium:SrdOnly", "true");

    [Fact]
    public async Task Owner_manages_custom_spells_under_srd_lock_and_other_users_get_404()
    {
        var (aliceJwt, _) = await RegisterAsync("alice");
        var (bobJwt, _) = await RegisterAsync("bob");

        using (var anonymous = await SendAsync(HttpMethod.Get, Route, jwt: null))
        {
            anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var created = await SendAsync(HttpMethod.Post, Route, aliceJwt, ValidRequest("Měsíční závoj", school: "illusion"));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var spell = await ReadJsonAsync(created);
        var spellId = spell.GetProperty("id").GetGuid();
        created.Headers.Location!.AbsolutePath.ShouldBe($"{Route}/{spellId}");
        spell.GetProperty("name").GetString().ShouldBe("Měsíční závoj");
        spell.GetProperty("source").GetString().ShouldBe("Vlastní");
        spell.GetProperty("page").ValueKind.ShouldBe(JsonValueKind.Null);
        spell.GetProperty("school").GetString().ShouldBe("Illusion");
        spell.GetProperty("classes").GetString().ShouldBe("Kouzelník, Čaroděj");
        spell.GetProperty("damageTypes").ValueKind.ShouldBe(JsonValueKind.Null);
        spell.GetProperty("description").GetString().ShouldBe("Zahalí tě **stříbrné** světlo.");
        spell.TryGetProperty("dataJson", out _).ShouldBeFalse();
        spell.TryGetProperty("key", out _).ShouldBeFalse();
        var createdAt = spell.GetProperty("updatedAt").GetDateTimeOffset();
        using (var createdDetail = await SendAsync(HttpMethod.Get, $"{Route}/{spellId}", aliceJwt))
        {
            (await ReadJsonAsync(createdDetail)).GetRawText().ShouldBe(spell.GetRawText());
        }

        using var bobCreated = await SendAsync(HttpMethod.Post, Route, bobJwt, ValidRequest("Bobova jiskra", school: "Evocation"));
        bobCreated.StatusCode.ShouldBe(HttpStatusCode.Created);
        var bobSpellId = (await ReadJsonAsync(bobCreated)).GetProperty("id").GetGuid();

        (await ListIdsAsync(aliceJwt)).ShouldBe([spellId]);
        (await ListIdsAsync(bobJwt)).ShouldBe([bobSpellId]);

        foreach (var (method, body) in new[] { (HttpMethod.Get, (object?)null), (HttpMethod.Put, ValidRequest("Ukradené")), (HttpMethod.Delete, null) })
        {
            using var foreign = await SendAsync(method, $"{Route}/{spellId}", bobJwt, body);
            foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound, method.Method);
        }

        using var missing = await SendAsync(HttpMethod.Put, $"{Route}/{Guid.CreateVersion7()}", aliceJwt, ValidRequest("Nic"));
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var updated = await SendAsync(HttpMethod.Put, $"{Route}/{spellId}", aliceJwt, ValidRequest("Sluneční závoj", school: "Evocation"));
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updatedSpell = await ReadJsonAsync(updated);
        updatedSpell.GetProperty("id").GetGuid().ShouldBe(spellId);
        updatedSpell.GetProperty("name").GetString().ShouldBe("Sluneční závoj");
        updatedSpell.GetProperty("school").GetString().ShouldBe("Evocation");
        updatedSpell.GetProperty("updatedAt").GetDateTimeOffset().ShouldBeGreaterThanOrEqualTo(createdAt);

        using (var detail = await SendAsync(HttpMethod.Get, $"{Route}/{spellId}", aliceJwt))
        {
            var stored = await ReadJsonAsync(detail);
            stored.GetProperty("name").GetString().ShouldBe("Sluneční závoj");
            stored.GetRawText().ShouldBe(updatedSpell.GetRawText());
        }

        // Character spells may reference official SRD spells and the caller's own custom spells only.
        var (srdSpellId, fullSpellId) = await OfficialSpellIdsAsync();
        var characterId = await CreateCharacterAsync(aliceJwt);
        var characterSpells = $"/api/v1/characters/{characterId}/spells";

        using (var ownCustom = await SendAsync(HttpMethod.Patch, characterSpells, aliceJwt, SpellsPayload(spellId, srdSpellId)))
        {
            ownCustom.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using (var foreignCustom = await SendAsync(HttpMethod.Patch, characterSpells, aliceJwt, SpellsPayload(bobSpellId)))
        {
            foreignCustom.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        }

        using (var nonSrd = await SendAsync(HttpMethod.Patch, characterSpells, aliceJwt, SpellsPayload(fullSpellId)))
        {
            nonSrd.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        }

        await AssertPublicCompendiumIsOfficialSrdOnlyAsync(aliceJwt, [spellId, bobSpellId], fullSpellId, "závoj");

        using var deleted = await SendAsync(HttpMethod.Delete, $"{Route}/{spellId}", aliceJwt);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ListIdsAsync(aliceJwt)).ShouldBeEmpty();
        (await ListIdsAsync(bobJwt)).ShouldBe([bobSpellId]);

        using (var gone = await SendAsync(HttpMethod.Get, $"{Route}/{spellId}", aliceJwt))
        {
            gone.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        // Deleting a custom spell leaves character sheets untouched; the entry keeps its own name and level.
        using var character = await SendAsync(HttpMethod.Get, $"/api/v1/characters/{characterId}", aliceJwt);
        var entries = (await ReadJsonAsync(character)).GetProperty("spellbook").GetProperty("spells").EnumerateArray().ToList();
        entries.Select(entry => entry.GetProperty("compendiumSpellId").GetGuid()).ShouldContain(spellId);
    }

    [Fact]
    public async Task Invalid_requests_return_422_problem_details()
    {
        var (jwt, _) = await RegisterAsync("validator");

        (string Field, object Body)[] cases =
        [
            ("Name", ValidRequest("")),
            ("Name", ValidRequest(new string('a', 81))),
            ("Level", ValidRequest("Kouzlo", level: 10)),
            ("Level", ValidRequest("Kouzlo", level: -1)),
            ("School", ValidRequest("Kouzlo", school: "Psionic")),
            ("School", ValidRequest("Kouzlo", school: "")),
            ("CastingTime", ValidRequest("Kouzlo", castingTime: "")),
            ("Range", ValidRequest("Kouzlo", range: new string('r', 201))),
            ("Classes", ValidRequest("Kouzlo", classes: new string('c', 201))),
            ("Description", ValidRequest("Kouzlo", description: new string('d', 10_001))),
        ];

        foreach (var (field, body) in cases)
        {
            using var response = await SendAsync(HttpMethod.Post, Route, jwt, body);
            response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity, field);
            response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
            var errors = (await ReadJsonAsync(response)).GetProperty("errors");
            errors.EnumerateObject().Select(error => error.Name).ShouldContain(name => string.Equals(name, field, StringComparison.OrdinalIgnoreCase), field);
        }

        (await ListIdsAsync(jwt)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Create_is_rejected_once_the_user_has_500_custom_spells()
    {
        var (jwt, userId) = await RegisterAsync("collector");

        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(CancellationToken);
            await using var command = new NpgsqlCommand($"""
                INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json,
                    level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                    classes, damage_types, saving_throws, updated_at)
                SELECT gen_random_uuid(), 'custom-' || n || '|hb:{userId:D}', 'cs', 'Kouzlo ' || n, 'Homebrew', false, 'Homebrew',
                    '{userId:D}', '{"{}"}', 1, 'Evocation', 'evocation', '1 akce', 'Sebe', 'V', 'Okamžité', false, false,
                    '{"{}"}', '{"{}"}', '{"{}"}', now()
                FROM generate_series(1, 500) AS n;
                """, connection);
            await command.ExecuteNonQueryAsync(CancellationToken);
        }

        (await ListIdsAsync(jwt)).Length.ShouldBe(500);

        using var overCap = await SendAsync(HttpMethod.Post, Route, jwt, ValidRequest("Pětisté první"));
        overCap.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var (otherJwt, _) = await RegisterAsync("newcomer");
        using var otherUser = await SendAsync(HttpMethod.Post, Route, otherJwt, ValidRequest("První kouzlo"));
        otherUser.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private async Task AssertPublicCompendiumIsOfficialSrdOnlyAsync(string jwt, Guid[] customIds, Guid fullSpellId, string customNamePart)
    {
        var officialSrdIds = await QueryIdsAsync("SELECT id FROM spells WHERE owner_user_id IS NULL AND is_srd");

        using (var list = await SendAsync(HttpMethod.Get, "/api/v1/spells?pageSize=100&language=cs", jwt))
        {
            var ids = (await ReadJsonAsync(list)).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();
            ids.ShouldNotBeEmpty();
            ids.ShouldAllBe(id => officialSrdIds.Contains(id));
        }

        foreach (var id in customIds.Append(fullSpellId))
        {
            using var detail = await SendAsync(HttpMethod.Get, $"/api/v1/spells/{id}", jwt);
            detail.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using (var search = await SendAsync(HttpMethod.Get, $"/api/v1/search?q={Uri.EscapeDataString(customNamePart)}&language=cs", jwt))
        {
            (await ReadJsonAsync(search)).EnumerateArray().ShouldBeEmpty();
        }

        using (var search = await SendAsync(HttpMethod.Get, "/api/v1/search?q=a&limit=50&language=cs", jwt))
        {
            var results = (await ReadJsonAsync(search)).EnumerateArray().ToList();
            results.Select(result => result.GetProperty("id").GetGuid()).ShouldNotContain(fullSpellId);
            results.Select(result => result.GetProperty("id").GetGuid()).ShouldNotContain(id => customIds.Contains(id));
        }

        using var filters = await SendAsync(HttpMethod.Get, "/api/v1/search/filters?language=cs", jwt);
        var filterJson = await ReadJsonAsync(filters);
        var sources = filterJson.GetProperty("sources").EnumerateArray().Select(source => source.GetString()).ToList();
        sources.ShouldNotContain("Homebrew");
        sources.ShouldNotContain("Vlastní");
        filterJson.GetProperty("schoolsOfMagic").EnumerateArray().Select(school => school.GetString()).ShouldBe(["evocation"]);
    }

    private async Task<(Guid SrdSpellId, Guid FullSpellId)> OfficialSpellIdsAsync()
    {
        var srd = await QueryIdsAsync("SELECT id FROM spells WHERE owner_user_id IS NULL AND is_srd ORDER BY key LIMIT 1");
        var full = await QueryIdsAsync("SELECT id FROM spells WHERE owner_user_id IS NULL AND NOT is_srd ORDER BY key LIMIT 1");
        return (srd.Single(), full.Single());
    }

    private async Task<HashSet<Guid>> QueryIdsAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(CancellationToken);
        var ids = new HashSet<Guid>();
        while (await reader.ReadAsync(CancellationToken))
        {
            ids.Add(reader.GetGuid(0));
        }

        return ids;
    }

    private async Task<Guid> CreateCharacterAsync(string jwt)
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/v1/characters", jwt, new
        {
            name = "Lunara",
            className = "Wizard",
            raceName = "Elf",
            abilityScores = new { strength = 8, dexterity = 14, constitution = 12, intelligence = 16, wisdom = 12, charisma = 10 },
            maxHitPoints = 8,
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    private static object SpellsPayload(params Guid[] spellIds) => new
    {
        spells = spellIds.Select((id, index) => new { name = $"Kouzlo {index}", level = 1, isPrepared = true, compendiumSpellId = (Guid?)id }).ToArray(),
    };

    private static object ValidRequest(
        string name,
        int level = 2,
        string school = "Illusion",
        string castingTime = "1 akce",
        string range = "Sebe",
        string? classes = "Kouzelník, Čaroděj",
        string? description = "Zahalí tě **stříbrné** světlo.") => new
        {
            name,
            level,
            school,
            castingTime,
            range,
            components = "V, S, M (kapka rosy)",
            duration = "Soustředění, až 1 minuta",
            classes,
            isRitual = false,
            requiresConcentration = true,
            damageTypes = (string?)null,
            savingThrow = (string?)null,
            description,
        };

    private async Task<Guid[]> ListIdsAsync(string jwt)
    {
        using var response = await SendAsync(HttpMethod.Get, Route, jwt);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return [.. (await ReadJsonAsync(response)).EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];
    }

    private async Task<(string Jwt, Guid UserId)> RegisterAsync(string name)
    {
        using var response = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"{name}@caroteka.test",
            userName = name,
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var auth = await ReadJsonAsync(response);
        return (auth.GetProperty("accessToken").GetString()!, auth.GetProperty("userId").GetGuid());
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? jwt, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (jwt is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await Client.SendAsync(request, CancellationToken);
    }

    private async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
