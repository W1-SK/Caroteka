using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Caroteka.Api.Features.Campaigns;
using Caroteka.Api.Features.Characters;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Caroteka.Tests.Integration.Campaigns;

// Both requests of a race have to finish their reads before either one writes. An external transaction holds a row
// lock (or an uncommitted conflicting row) that both writes queue behind; once both backends wait, it is released.
public class CharacterCampaignRaceTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string Password = "CorrectHorseBattery99!";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Parallel_joins_linking_one_character_into_two_campaigns_link_it_once()
    {
        using var factory = Database.CreateFactory();
        using var dm = await DungeonMasterAsync(factory);
        using var player = await PlayerAsync(factory, "pippin");
        var amber = await CreateCampaignAsync(dm, "Amber");
        var basalt = await CreateCampaignAsync(dm, "Basalt");
        var characterId = await CreateCharacterAsync(player, campaignId: null);

        var statuses = await RaceAsync(
            "SELECT id FROM characters WHERE id = @id FOR UPDATE",
            characterId,
            commit: true,
            () => JoinAsync(player, amber.InviteCode!, characterId),
            () => JoinAsync(player, basalt.InviteCode!, characterId));

        statuses.Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);

        var linkedFrom = await ScalarListAsync<Guid>("SELECT campaign_id FROM campaign_members WHERE character_id = @id", characterId);
        var campaignOfCharacter = await ScalarAsync<Guid>("SELECT campaign_id FROM characters WHERE id = @id", characterId);
        linkedFrom.ShouldHaveSingleItem().ShouldBe(campaignOfCharacter);
    }

    [Fact]
    public async Task Parallel_creates_into_one_campaign_link_only_one_character()
    {
        using var factory = Database.CreateFactory();
        using var dm = await DungeonMasterAsync(factory);
        using var player = await PlayerAsync(factory, "merry");
        var campaign = await CreateCampaignAsync(dm, "Amber");
        (await JoinAsync(player, campaign.InviteCode!, characterId: null)).ShouldBe(HttpStatusCode.OK);

        var statuses = await RaceAsync(
            "SELECT id FROM campaign_members WHERE campaign_id = @id AND member_role = 'Player' FOR UPDATE",
            campaign.Id,
            commit: true,
            async () => await CreateCharacterStatusAsync(player, campaign.Id),
            async () => await CreateCharacterStatusAsync(player, campaign.Id));

        statuses.Order().ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        await AssertSingleLinkAsync(campaign.Id);
        (await ScalarAsync<long>("SELECT count(*) FROM characters WHERE owner_user_id = @id", player.UserId)).ShouldBe(1);
    }

    [Fact]
    public async Task Parallel_joins_of_one_user_into_one_campaign_both_succeed_with_one_membership()
    {
        using var factory = Database.CreateFactory();
        using var dm = await DungeonMasterAsync(factory);
        using var player = await PlayerAsync(factory, "frodo");
        var campaign = await CreateCampaignAsync(dm, "Amber");

        var statuses = await RaceAsync(
            $"""
            INSERT INTO campaign_members (id, campaign_id, user_id, member_role, joined_at, allows_dm_stat_edits)
            VALUES (gen_random_uuid(), @id, '{player.UserId}', 'Player', now(), false)
            """,
            campaign.Id,
            commit: false,
            () => JoinAsync(player, campaign.InviteCode!, characterId: null),
            () => JoinAsync(player, campaign.InviteCode!, characterId: null));

        statuses.ShouldAllBe(status => status == HttpStatusCode.OK);
        (await ScalarAsync<long>(
            $"SELECT count(*) FROM campaign_members WHERE campaign_id = @id AND user_id = '{player.UserId}'",
            campaign.Id)).ShouldBe(1);
    }

    [Fact]
    public async Task Create_racing_a_join_for_the_same_membership_leaves_one_consistent_link()
    {
        using var factory = Database.CreateFactory();
        using var dm = await DungeonMasterAsync(factory);
        using var player = await PlayerAsync(factory, "sam");
        var campaign = await CreateCampaignAsync(dm, "Amber");
        (await JoinAsync(player, campaign.InviteCode!, characterId: null)).ShouldBe(HttpStatusCode.OK);
        var existingId = await CreateCharacterAsync(player, campaignId: null);

        var statuses = await RaceAsync(
            "SELECT id FROM campaign_members WHERE campaign_id = @id AND member_role = 'Player' FOR UPDATE",
            campaign.Id,
            commit: true,
            async () => await CreateCharacterStatusAsync(player, campaign.Id),
            () => JoinAsync(player, campaign.InviteCode!, existingId));

        // Whichever links first wins; a join that runs second replaces the link, a create that runs second gets 409.
        statuses.ShouldAllBe(status => status == HttpStatusCode.OK || status == HttpStatusCode.Created || status == HttpStatusCode.Conflict);
        statuses.ShouldContain(status => status != HttpStatusCode.Conflict);
        await AssertSingleLinkAsync(campaign.Id);
    }

    [Fact]
    public async Task Join_racing_campaign_deletion_returns_422()
    {
        using var factory = Database.CreateFactory();
        using var dm = await DungeonMasterAsync(factory);
        using var player = await PlayerAsync(factory, "rosie");
        var campaign = await CreateCampaignAsync(dm, "Amber");

        var statuses = await RaceAsync(
            "DELETE FROM campaigns WHERE id = @id",
            campaign.Id,
            commit: true,
            () => JoinAsync(player, campaign.InviteCode!, characterId: null));

        statuses.ShouldBe([HttpStatusCode.UnprocessableEntity]);
    }

    [Fact]
    public async Task Create_racing_campaign_deletion_returns_422_and_writes_nothing()
    {
        using var factory = Database.CreateFactory();
        using var dm = await DungeonMasterAsync(factory);
        using var player = await PlayerAsync(factory, "lobelia");
        var campaign = await CreateCampaignAsync(dm, "Amber");
        (await JoinAsync(player, campaign.InviteCode!, characterId: null)).ShouldBe(HttpStatusCode.OK);

        var statuses = await RaceAsync(
            "DELETE FROM campaigns WHERE id = @id",
            campaign.Id,
            commit: true,
            async () => await CreateCharacterStatusAsync(player, campaign.Id));

        statuses.ShouldBe([HttpStatusCode.UnprocessableEntity]);
        (await ScalarAsync<long>("SELECT count(*) FROM characters WHERE owner_user_id = @id", player.UserId)).ShouldBe(0);
    }

    [Fact]
    public async Task Parallel_level_ups_of_one_character_apply_once_and_report_409()
    {
        using var factory = Database.CreateFactory();
        using var player = await PlayerAsync(factory, "bilbo");
        var characterId = await CreateCharacterAsync(player, campaignId: null);

        var statuses = await RaceAsync(
            "SELECT id FROM characters WHERE id = @id FOR UPDATE",
            characterId,
            commit: true,
            () => LevelUpAsync(player, characterId),
            () => LevelUpAsync(player, characterId));

        statuses.Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        (await ScalarAsync<int>("SELECT level FROM characters WHERE id = @id", characterId)).ShouldBe(2);
    }

    [Theory]
    [InlineData("delete-campaign")]
    [InlineData("remove-member")]
    public async Task Campaign_writes_detaching_a_character_retry_after_a_concurrent_character_edit(string operation)
    {
        using var factory = Database.CreateFactory();
        using var dm = await DungeonMasterAsync(factory);
        using var player = await PlayerAsync(factory, "hamfast");
        var campaign = await CreateCampaignAsync(dm, "Amber");
        var characterId = await CreateCharacterAsync(player, campaignId: null);
        (await JoinAsync(player, campaign.InviteCode!, characterId)).ShouldBe(HttpStatusCode.OK);

        var path = operation == "delete-campaign"
            ? $"/api/v1/campaigns/{campaign.Id}"
            : $"/api/v1/campaigns/{campaign.Id}/members/{player.UserId}";

        var statuses = await RaceAsync(
            "UPDATE characters SET updated_at = now() WHERE id = @id",
            characterId,
            commit: true,
            () => DeleteAsync(dm, path));

        statuses.ShouldBe([HttpStatusCode.NoContent]);
        (await ScalarAsync<Guid?>("SELECT campaign_id FROM characters WHERE id = @id", characterId)).ShouldBeNull();
    }

    private async Task<HttpStatusCode[]> RaceAsync(
        string blockingSql,
        Guid id,
        bool commit,
        params Func<Task<HttpStatusCode>>[] requests)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var blocker = await connection.BeginTransactionAsync(_cancellationToken);
        await using (var command = new NpgsqlCommand(blockingSql, connection, blocker))
        {
            command.Parameters.AddWithValue("id", id);
            await command.ExecuteNonQueryAsync(_cancellationToken);
        }

        var running = requests.Select(request => request()).ToArray();
        await RowLockWaits.WaitForBlockedBackendsAsync(Database.ConnectionString, requests.Length, _cancellationToken);

        if (commit)
        {
            await blocker.CommitAsync(_cancellationToken);
        }
        else
        {
            await blocker.RollbackAsync(_cancellationToken);
        }

        return await Task.WhenAll(running);
    }

    private async Task AssertSingleLinkAsync(Guid campaignId)
    {
        var linkedCharacters = await ScalarListAsync<Guid>("SELECT id FROM characters WHERE campaign_id = @id", campaignId);
        var memberCharacter = await ScalarAsync<Guid>(
            "SELECT character_id FROM campaign_members WHERE campaign_id = @id AND member_role = 'Player'",
            campaignId);
        linkedCharacters.ShouldHaveSingleItem().ShouldBe(memberCharacter);
    }

    private async Task<T> ScalarAsync<T>(string sql, Guid id) => (await ScalarListAsync<T>(sql, id)).ShouldHaveSingleItem();

    private async Task<List<T>> ScalarListAsync<T>(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        var values = new List<T>();
        await using var reader = await command.ExecuteReaderAsync(_cancellationToken);
        while (await reader.ReadAsync(_cancellationToken))
        {
            values.Add(reader.GetFieldValue<T>(0));
        }

        return values;
    }

    private async Task<HttpStatusCode> JoinAsync(UserClient user, string inviteCode, Guid? characterId)
    {
        using var response = await user.Client.PostAsJsonAsync("/api/v1/campaigns/join", new { inviteCode, characterId }, _cancellationToken);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> LevelUpAsync(UserClient user, Guid characterId)
    {
        using var response = await user.Client.PostAsJsonAsync(
            $"/api/v1/characters/{characterId}/level-up",
            new { additionalHitPoints = 5 },
            _cancellationToken);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> DeleteAsync(UserClient user, string path)
    {
        using var response = await user.Client.DeleteAsync(path, _cancellationToken);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> CreateCharacterStatusAsync(UserClient user, Guid? campaignId)
    {
        using var response = await PostCharacterAsync(user, campaignId);
        return response.StatusCode;
    }

    private async Task<Guid> CreateCharacterAsync(UserClient user, Guid? campaignId)
    {
        using var response = await PostCharacterAsync(user, campaignId);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken))!.Id;
    }

    private Task<HttpResponseMessage> PostCharacterAsync(UserClient user, Guid? campaignId) =>
        user.Client.PostAsJsonAsync("/api/v1/characters", new
        {
            name = "Hobbit",
            className = "Rogue",
            raceName = "Halfling",
            abilityScores = new { strength = 8, dexterity = 16, constitution = 12, intelligence = 10, wisdom = 12, charisma = 14 },
            maxHitPoints = 9,
            campaignId,
        }, _cancellationToken);

    private async Task<CampaignDetailDto> CreateCampaignAsync(UserClient dm, string name)
    {
        using var response = await dm.Client.PostAsJsonAsync("/api/v1/campaigns", new { name }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CampaignDetailDto>(_cancellationToken))!;
    }

    private async Task<UserClient> DungeonMasterAsync(CarotekaApiFactory factory)
    {
        var dm = await PlayerAsync(factory, "gandalf");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.Include(u => u.Roles).SingleAsync(u => u.Id == dm.UserId, _cancellationToken);
        user.GrantRole(AppRole.DungeonMaster);
        await db.SaveChangesAsync(_cancellationToken);
        return dm;
    }

    private async Task<UserClient> PlayerAsync(CarotekaApiFactory factory, string name)
    {
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"{name}@shire.test",
            userName = name,
            password = Password,
            passwordConfirmation = Password,
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return new UserClient(client, auth.UserId);
    }

    private sealed record UserClient(HttpClient Client, Guid UserId) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }
}
