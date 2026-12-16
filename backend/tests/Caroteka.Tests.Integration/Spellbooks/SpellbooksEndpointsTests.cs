using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Tests.Integration.Compendium;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Npgsql;

namespace Caroteka.Tests.Integration.Spellbooks;

// Runs with the SRD lock on: a public deployment must still let users put their own custom spells into spellbooks.
public class SpellbooksEndpointsTests(PostgresFixture database) : CompendiumApiTest(database)
{
    private const string Route = "/api/v1/spellbooks";

    protected override CarotekaApiFactory Configure(CarotekaApiFactory factory) => factory.WithSetting("Compendium:SrdOnly", "true");

    [Fact]
    public async Task Owner_creates_reads_updates_and_deletes_a_spellbook_with_custom_and_srd_spells()
    {
        var (jwt, _) = await RegisterAsync("elara");
        var (srdSpellId, srdName, srdLevel, srdSchool) = await OfficialSrdSpellAsync();
        var customSpellId = await CreateCustomSpellAsync(jwt, "Měsíční závoj", level: 2, school: "Illusion");
        var characterId = await CreateCharacterAsync(jwt, "Elara Měsíčnice");

        using (var anonymous = await SendAsync(HttpMethod.Get, Route, jwt: null))
        {
            anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var created = await SendAsync(HttpMethod.Post, Route, jwt, new
        {
            title = "  Elařina kniha kouzel  ",
            characterId,
            spells = new object[]
            {
                new { spellId = customSpellId, isCustom = false, name = "Podvrh", level = 9, school = "Necromancy" },
                new { spellId = srdSpellId },
            },
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var book = await ReadJsonAsync(created);
        var bookId = book.GetProperty("id").GetGuid();
        created.Headers.Location!.AbsolutePath.ShouldBe($"{Route}/{bookId}");
        book.GetProperty("title").GetString().ShouldBe("Elařina kniha kouzel");
        book.GetProperty("characterId").GetGuid().ShouldBe(characterId);
        book.GetProperty("characterName").GetString().ShouldBe("Elara Měsíčnice");
        var createdAt = book.GetProperty("updatedAt").GetDateTimeOffset();

        var spells = book.GetProperty("spells").EnumerateArray().ToList();
        spells.Count.ShouldBe(2);
        spells[0].GetProperty("spellId").GetGuid().ShouldBe(customSpellId);
        spells[0].GetProperty("isCustom").GetBoolean().ShouldBeTrue();
        spells[0].GetProperty("name").GetString().ShouldBe("Měsíční závoj");
        spells[0].GetProperty("level").GetInt32().ShouldBe(2);
        spells[0].GetProperty("school").GetString().ShouldBe("Illusion");
        spells[1].GetProperty("spellId").GetGuid().ShouldBe(srdSpellId);
        spells[1].GetProperty("isCustom").GetBoolean().ShouldBeFalse();
        spells[1].GetProperty("name").GetString().ShouldBe(srdName);
        spells[1].GetProperty("level").GetInt32().ShouldBe(srdLevel);
        spells[1].GetProperty("school").GetString().ShouldBe(srdSchool);

        using (var detail = await SendAsync(HttpMethod.Get, $"{Route}/{bookId}", jwt))
        {
            detail.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ReadJsonAsync(detail)).GetRawText().ShouldBe(book.GetRawText());
        }

        using var updated = await SendAsync(HttpMethod.Put, $"{Route}/{bookId}", jwt, new
        {
            title = "Léčení a ochrana",
            characterId = (Guid?)null,
            spells = new[] { new { spellId = srdSpellId }, new { spellId = customSpellId } },
        });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updatedBook = await ReadJsonAsync(updated);
        updatedBook.GetProperty("id").GetGuid().ShouldBe(bookId);
        updatedBook.GetProperty("title").GetString().ShouldBe("Léčení a ochrana");
        updatedBook.GetProperty("characterId").ValueKind.ShouldBe(JsonValueKind.Null);
        updatedBook.GetProperty("characterName").ValueKind.ShouldBe(JsonValueKind.Null);
        SpellIds(updatedBook).ShouldBe([srdSpellId, customSpellId]);
        updatedBook.GetProperty("updatedAt").GetDateTimeOffset().ShouldBeGreaterThanOrEqualTo(createdAt);

        using var second = await SendAsync(HttpMethod.Post, Route, jwt, new { title = "Druhá", spells = Array.Empty<object>() });
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        var secondId = (await ReadJsonAsync(second)).GetProperty("id").GetGuid();

        // Two requests can land on the same clock reading on coarse timers, so the order is made explicit.
        await ExecuteAsync($"UPDATE spellbooks SET updated_at = updated_at - interval '1 minute' WHERE id = '{bookId:D}'");
        (await ListIdsAsync(jwt)).ShouldBe([secondId, bookId]);

        using var deleted = await SendAsync(HttpMethod.Delete, $"{Route}/{bookId}", jwt);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ListIdsAsync(jwt)).ShouldBe([secondId]);

        using (var gone = await SendAsync(HttpMethod.Get, $"{Route}/{bookId}", jwt))
        {
            gone.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var customSpell = await SendAsync(HttpMethod.Get, $"/api/v1/homebrew/spells/{customSpellId}", jwt);
        customSpell.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Other_users_get_404_and_do_not_see_the_spellbook()
    {
        var (aliceJwt, _) = await RegisterAsync("alice");
        var (bobJwt, _) = await RegisterAsync("bob");
        var bookId = await CreateSpellbookAsync(aliceJwt, "Alicina kniha");

        (await ListIdsAsync(bobJwt)).ShouldBeEmpty();

        foreach (var (method, body) in new[] { (HttpMethod.Get, (object?)null), (HttpMethod.Put, new { title = "Ukradená", spells = Array.Empty<object>() }), (HttpMethod.Delete, null) })
        {
            using var foreign = await SendAsync(method, $"{Route}/{bookId}", bobJwt, body);
            foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound, method.Method);
        }

        using (var missing = await SendAsync(HttpMethod.Put, $"{Route}/{Guid.CreateVersion7()}", aliceJwt, new { title = "Nic", spells = Array.Empty<object>() }))
        {
            missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var stillThere = await SendAsync(HttpMethod.Get, $"{Route}/{bookId}", aliceJwt);
        (await ReadJsonAsync(stillThere)).GetProperty("title").GetString().ShouldBe("Alicina kniha");
    }

    [Fact]
    public async Task Inaccessible_characters_and_spells_are_rejected_with_the_same_message()
    {
        var (aliceJwt, _) = await RegisterAsync("alice");
        var (bobJwt, _) = await RegisterAsync("bob");
        var bobCharacterId = await CreateCharacterAsync(bobJwt, "Bob");
        var bobSpellId = await CreateCustomSpellAsync(bobJwt, "Bobova jiskra", level: 1, school: "Evocation");
        var (srdSpellId, _, _, _) = await OfficialSrdSpellAsync();
        var nonSrdSpellId = (await QueryIdsAsync("SELECT id FROM spells WHERE owner_user_id IS NULL AND NOT is_srd ORDER BY key LIMIT 1")).Single();

        var foreignCharacter = await PostErrorsAsync(aliceJwt, new { title = "Kniha", characterId = bobCharacterId, spells = Array.Empty<object>() });
        var missingCharacter = await PostErrorsAsync(aliceJwt, new { title = "Kniha", characterId = Guid.CreateVersion7(), spells = Array.Empty<object>() });
        foreignCharacter.ShouldBe(missingCharacter);
        foreignCharacter.Keys.ShouldBe(["characterId"]);

        var spellErrors = await PostErrorsAsync(aliceJwt, new
        {
            title = "Kniha",
            spells = new[] { new { spellId = srdSpellId }, new { spellId = bobSpellId }, new { spellId = nonSrdSpellId }, new { spellId = Guid.CreateVersion7() } },
        });
        spellErrors.Keys.Order().ShouldBe(["spells[1].spellId", "spells[2].spellId", "spells[3].spellId"]);
        spellErrors.Values.Distinct().Count().ShouldBe(1);

        (await ListIdsAsync(aliceJwt)).ShouldBeEmpty();

        // Bob's own spell and character are fine for Bob.
        using var bobBook = await SendAsync(HttpMethod.Post, Route, bobJwt, new { title = "Bobova", characterId = bobCharacterId, spells = new[] { new { spellId = bobSpellId } } });
        bobBook.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Invalid_requests_return_422_problem_details()
    {
        var (jwt, _) = await RegisterAsync("validator");
        var (srdSpellId, _, _, _) = await OfficialSrdSpellAsync();

        (string Field, object Body)[] cases =
        [
            ("title", new { title = "", spells = Array.Empty<object>() }),
            ("title", new { title = "   ", spells = Array.Empty<object>() }),
            ("title", new { title = new string('a', 61), spells = Array.Empty<object>() }),
            ("spells", new { title = "Kniha", spells = (object[]?)null }),
            ("spells", new { title = "Kniha", spells = Enumerable.Range(0, 501).Select(_ => new { spellId = Guid.CreateVersion7() }).ToArray() }),
            ("spells[0].spellId", new { title = "Kniha", spells = new[] { new { spellId = Guid.Empty } } }),
            ("spells[1].spellId", new { title = "Kniha", spells = new[] { new { spellId = srdSpellId }, new { spellId = srdSpellId } } }),
            ("characterId", new { title = "Kniha", characterId = Guid.Empty, spells = Array.Empty<object>() }),
        ];

        foreach (var (field, body) in cases)
        {
            using var response = await SendAsync(HttpMethod.Post, Route, jwt, body);
            response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity, field);
            response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
            var errors = (await ReadJsonAsync(response)).GetProperty("errors");
            errors.EnumerateObject().Select(error => error.Name).ShouldContain(field, field);
        }

        (await ListIdsAsync(jwt)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Custom_spell_changes_and_deletes_and_character_deletes_show_up_in_the_spellbook()
    {
        var (jwt, _) = await RegisterAsync("elara");
        var (srdSpellId, _, _, _) = await OfficialSrdSpellAsync();
        var customSpellId = await CreateCustomSpellAsync(jwt, "Měsíční závoj", level: 2, school: "Illusion");
        var characterId = await CreateCharacterAsync(jwt, "Elara");
        var bookId = await CreateSpellbookAsync(jwt, "Kniha", characterId, customSpellId, srdSpellId);

        using (var edit = await SendAsync(HttpMethod.Put, $"/api/v1/homebrew/spells/{customSpellId}", jwt, CustomSpellRequest("Sluneční závoj", level: 4, school: "Evocation")))
        {
            edit.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var book = await GetBookAsync(jwt, bookId);
        var custom = book.GetProperty("spells")[0];
        custom.GetProperty("name").GetString().ShouldBe("Sluneční závoj");
        custom.GetProperty("level").GetInt32().ShouldBe(4);
        custom.GetProperty("school").GetString().ShouldBe("Evocation");

        using (var delete = await SendAsync(HttpMethod.Delete, $"/api/v1/homebrew/spells/{customSpellId}", jwt))
        {
            delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        SpellIds(await GetBookAsync(jwt, bookId)).ShouldBe([srdSpellId]);

        using (var deleteCharacter = await SendAsync(HttpMethod.Delete, $"/api/v1/characters/{characterId}", jwt))
        {
            deleteCharacter.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        book = await GetBookAsync(jwt, bookId);
        book.GetProperty("characterId").ValueKind.ShouldBe(JsonValueKind.Null);
        book.GetProperty("characterName").ValueKind.ShouldBe(JsonValueKind.Null);
        SpellIds(book).ShouldBe([srdSpellId]);
    }

    [Fact]
    public async Task Official_spells_hidden_by_the_srd_lock_are_left_out_of_the_response_but_survive_updates()
    {
        var (jwt, _) = await RegisterAsync("elara");
        var (srdSpellId, _, _, _) = await OfficialSrdSpellAsync();
        var nonSrdSpellIds = (await QueryIdsAsync("SELECT id FROM spells WHERE owner_user_id IS NULL AND NOT is_srd ORDER BY key LIMIT 2")).ToArray();
        nonSrdSpellIds.Length.ShouldBe(2);
        var customSpellId = await CreateCustomSpellAsync(jwt, "Měsíční závoj", level: 2, school: "Illusion");

        await using var fullContent = Database.CreateFactory();
        using var fullClient = fullContent.CreateClient();

        // Saved while the deployment still served full content.
        Guid bookId;
        using (var created = await SendAsync(fullClient, HttpMethod.Post, Route, jwt, new
        {
            title = "Kniha",
            spells = new[] { nonSrdSpellIds[0], srdSpellId, nonSrdSpellIds[1] }.Select(id => new { spellId = id }).ToArray(),
        }))
        {
            created.StatusCode.ShouldBe(HttpStatusCode.Created);
            bookId = (await ReadJsonAsync(created)).GetProperty("id").GetGuid();
        }

        SpellIds(await GetBookAsync(jwt, bookId)).ShouldBe([srdSpellId]);

        using (var updated = await SendAsync(HttpMethod.Put, $"{Route}/{bookId}", jwt, new
        {
            title = "Kniha",
            spells = new[] { new { spellId = customSpellId }, new { spellId = srdSpellId } },
        }))
        {
            updated.StatusCode.ShouldBe(HttpStatusCode.OK);
            SpellIds(await ReadJsonAsync(updated)).ShouldBe([customSpellId, srdSpellId]);
        }

        using var unlocked = await SendAsync(fullClient, HttpMethod.Get, $"{Route}/{bookId}", jwt);
        unlocked.StatusCode.ShouldBe(HttpStatusCode.OK);
        SpellIds(await ReadJsonAsync(unlocked)).ShouldBe([customSpellId, srdSpellId, nonSrdSpellIds[0], nonSrdSpellIds[1]]);
    }

    [Fact]
    public async Task Create_is_rejected_once_the_user_has_50_spellbooks()
    {
        var (jwt, userId) = await RegisterAsync("collector");
        await ExecuteAsync($"""
            INSERT INTO spellbooks (id, owner_user_id, title, created_at, updated_at)
            SELECT gen_random_uuid(), '{userId:D}', 'Kniha ' || n, now(), now() FROM generate_series(1, 50) AS n
            """);

        (await ListIdsAsync(jwt)).Length.ShouldBe(50);

        using var overCap = await SendAsync(HttpMethod.Post, Route, jwt, new { title = "Padesátá první", spells = Array.Empty<object>() });
        overCap.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var (otherJwt, _) = await RegisterAsync("newcomer");
        using var otherUser = await SendAsync(HttpMethod.Post, Route, otherJwt, new { title = "První", spells = Array.Empty<object>() });
        otherUser.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static Guid[] SpellIds(JsonElement book) =>
        [.. book.GetProperty("spells").EnumerateArray().Select(spell => spell.GetProperty("spellId").GetGuid())];

    private async Task<Dictionary<string, string>> PostErrorsAsync(string jwt, object body)
    {
        using var response = await SendAsync(HttpMethod.Post, Route, jwt, body);
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        return (await ReadJsonAsync(response)).GetProperty("errors").EnumerateObject()
            .ToDictionary(error => error.Name, error => string.Join("|", error.Value.EnumerateArray().Select(message => message.GetString())));
    }

    private async Task<JsonElement> GetBookAsync(string jwt, Guid bookId)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{Route}/{bookId}", jwt);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadJsonAsync(response);
    }

    private async Task<Guid> CreateSpellbookAsync(string jwt, string title, Guid? characterId = null, params Guid[] spellIds)
    {
        using var response = await SendAsync(HttpMethod.Post, Route, jwt, new
        {
            title,
            characterId,
            spells = spellIds.Select(id => new { spellId = id }).ToArray(),
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    private async Task<Guid[]> ListIdsAsync(string jwt)
    {
        using var response = await SendAsync(HttpMethod.Get, Route, jwt);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return [.. (await ReadJsonAsync(response)).EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];
    }

    private async Task<(Guid Id, string Name, int Level, string School)> OfficialSrdSpellAsync()
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(CancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT id, name, level, school FROM spells WHERE owner_user_id IS NULL AND is_srd ORDER BY key, language LIMIT 1",
            connection);
        await using var reader = await command.ExecuteReaderAsync(CancellationToken);
        (await reader.ReadAsync(CancellationToken)).ShouldBeTrue();
        return (reader.GetGuid(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3));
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

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken);
    }

    private async Task<Guid> CreateCustomSpellAsync(string jwt, string name, int level, string school)
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/v1/homebrew/spells", jwt, CustomSpellRequest(name, level, school));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    private static object CustomSpellRequest(string name, int level, string school) => new
    {
        name,
        level,
        school,
        castingTime = "1 akce",
        range = "Sebe",
        components = "V, S",
        duration = "Okamžité",
        isRitual = false,
        requiresConcentration = false,
    };

    private async Task<Guid> CreateCharacterAsync(string jwt, string name)
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/v1/characters", jwt, new
        {
            name,
            className = "Wizard",
            raceName = "Elf",
            abilityScores = new { strength = 8, dexterity = 14, constitution = 12, intelligence = 16, wisdom = 12, charisma = 10 },
            maxHitPoints = 8,
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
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

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? jwt, object? body = null) =>
        SendAsync(Client, method, url, jwt, body);

    private async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url, string? jwt, object? body = null)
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

        return await client.SendAsync(request, CancellationToken);
    }

    private async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
