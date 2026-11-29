using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Compendium;
using Caroteka.Importer;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Caroteka.Tests.Integration.Compendium;

public class SrdLockTests(PostgresFixture database) : CompendiumApiTest(database)
{
    protected override CarotekaApiFactory Configure(CarotekaApiFactory factory) => factory.WithSetting("Compendium:SrdOnly", "true");

    [Fact]
    public async Task Locked_api_lists_only_srd_records_and_falls_back_to_the_srd_original()
    {
        // The Czech Fireball is a commercial translation, so the English SRD record takes its place.
        var page = await GetJsonAsync("/api/v1/spells?language=cs");

        page.GetProperty("items").EnumerateArray()
            .Select(item => $"{item.GetProperty("key").GetString()}/{item.GetProperty("language").GetString()}")
            .ShouldBe(["acid-arrow|phb/en", "fireball|phb/en"]);
        (await GetKeysAsync("/api/v1/books")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Locked_api_hides_non_srd_details()
    {
        var czech = CompendiumId.Create(CompendiumCategory.Spell, "fireball|phb", CompendiumLanguage.Czech);
        var nonSrd = CompendiumId.Create(CompendiumCategory.Spell, "detect-testing|phb", CompendiumLanguage.English);

        using var czechResponse = await Client.GetAsync($"/api/v1/spells/{czech}", CancellationToken);
        using var nonSrdResponse = await Client.GetAsync($"/api/v1/spells/{nonSrd}", CancellationToken);

        czechResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        nonSrdResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}

public class UnconfiguredContextTests(PostgresFixture database) : CompendiumApiTest(database)
{
    [Fact]
    public async Task Context_without_compendium_options_keeps_the_srd_lock_on()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>();
        options.UseCarotekaPostgres(Database.ConnectionString);
        await using var db = new ApplicationDbContext(options.Options);

        (await db.Spells.CountAsync(CancellationToken)).ShouldBe(2);
        (await db.Spells.IgnoreQueryFilters().CountAsync(CancellationToken)).ShouldBe(5);
    }
}

public class SrdScopeImportTests(PostgresFixture database) : CompendiumApiTest(database)
{
    private protected override ImportScope Scope => ImportScope.Srd;

    [Fact]
    public async Task Srd_translation_is_served_in_czech()
    {
        (await GetNamesAsync("/api/v1/spells?language=cs")).ShouldBe(["Kyselinová střela", "Ohnivá koule"]);
    }
}

public class HomebrewVisibilityTests(PostgresFixture database) : CompendiumApiTest(database)
{
    [Fact]
    public async Task Homebrew_is_hidden_from_public_reads()
    {
        var owner = Guid.NewGuid();
        var id = Guid.NewGuid();
        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(CancellationToken);
            await using var command = new NpgsqlCommand($"""
                INSERT INTO users (id, email, normalized_email, user_name, normalized_user_name, password_hash, security_stamp, created_at)
                VALUES ('{owner}', 'hb-{owner:N}@caroteka.test', 'hb-{owner:N}@caroteka.test', 'hb_{owner.ToString("N")[..12]}', 'hb_{owner.ToString("N")[..12]}', 'hash', gen_random_uuid(), now());
                INSERT INTO conditions (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json,
                    condition_type, condition_type_token)
                VALUES ('{id}', 'cursed|hb:{owner}', 'en', 'Cursed', 'HB', false, 'Homebrew', '{owner}', '{"{}"}', 'Condition', 'condition');
                """, connection);
            await command.ExecuteNonQueryAsync(CancellationToken);
        }

        (await GetNamesAsync("/api/v1/conditions?language=en")).ShouldNotContain("Cursed");
        using var response = await Client.GetAsync($"/api/v1/conditions/{id}", CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Public_collections_serve_official_content_only_even_to_the_owner()
    {
        var (ownerId, ownerToken) = await RegisterAsync("owner@caroteka.test", "HbOwner");
        var (_, otherToken) = await RegisterAsync("other@caroteka.test", "OtherUser");
        var id = Guid.NewGuid();

        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(CancellationToken);
            await using var command = new NpgsqlCommand($"""
                INSERT INTO conditions (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json,
                    condition_type, condition_type_token)
                VALUES ('{id}', 'cursed|hb:{ownerId:D}', 'en', 'Cursed', 'HB', false, 'Homebrew', '{ownerId:D}', '{"{}"}', 'Condition', 'condition');
                """, connection);
            await command.ExecuteNonQueryAsync(CancellationToken);
        }

        // Homebrew is read through its own endpoints, so the public collections stay identical for every caller.
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        (await GetNamesAsync("/api/v1/conditions?language=en")).ShouldNotContain("Cursed");
        (await Client.GetAsync($"/api/v1/conditions/{id}", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherToken);
        (await GetNamesAsync("/api/v1/conditions?language=en")).ShouldNotContain("Cursed");
        (await Client.GetAsync($"/api/v1/conditions/{id}", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Homebrew_spell_is_absent_from_spells_and_search_for_its_owner()
    {
        var (ownerId, ownerToken) = await RegisterAsync("spellowner@caroteka.test", "SpellOwner");
        var id = Guid.NewGuid();
        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(CancellationToken);
            await using var command = new NpgsqlCommand($"""
                INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json, description_md,
                    level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                    classes, damage_types, saving_throws, updated_at)
                VALUES ('{id}', 'fireball|hb:{ownerId:D}', 'en', 'Fireball Deluxe', 'HB', false, 'Homebrew', '{ownerId:D}', '{"{}"}', 'Mine.',
                    3, 'Evocation', 'evocation', '1 action', 'Self', 'V', 'Instantaneous', false, false, '{"{}"}', '{"{}"}', '{"{}"}', now());
                """, connection);
            await command.ExecuteNonQueryAsync(CancellationToken);
        }

        foreach (var token in new[] { null, ownerToken })
        {
            Client.DefaultRequestHeaders.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);

            (await GetNamesAsync("/api/v1/spells?language=en&search=fireball")).ShouldBe(["Fireball"]);
            (await Client.GetAsync($"/api/v1/spells/{id}", CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await GetJsonAsync("/api/v1/search?q=fireball&language=en")).EnumerateArray()
                .Select(item => item.GetProperty("name").GetString()).ShouldBe(["Fireball"]);
        }
    }

    private async Task<(Guid UserId, string AccessToken)> RegisterAsync(string email, string userName)
    {
        using var response = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName,
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(CancellationToken));
        return (doc.RootElement.GetProperty("userId").GetGuid(), doc.RootElement.GetProperty("accessToken").GetString()!);
    }
}
