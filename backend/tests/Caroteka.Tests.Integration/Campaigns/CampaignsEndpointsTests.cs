using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Caroteka.Api.Features.Campaigns;
using Caroteka.Api.Features.Characters;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Campaigns;

public partial class CampaignsEndpointsTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Creating_and_managing_campaign_requires_dungeon_master_role_and_ownership()
    {
        using var factory = Database.CreateFactory();
        using var playerClient = CreateHttpsClient(factory);
        using var dmClient = CreateHttpsClient(factory);
        using var otherDmClient = CreateHttpsClient(factory);

        var (playerJwt, _) = await RegisterAsync(playerClient, "player@camp.test", "CampPlayer");
        var dmId = await RegisterAndPromoteAsync(factory, dmClient, "dm@camp.test", "CampDm", AppRole.DungeonMaster);
        var (dmJwt, _) = await LoginAsync(dmClient, "dm@camp.test");
        await RegisterAndPromoteAsync(factory, otherDmClient, "otherdm@camp.test", "OtherDm", AppRole.DungeonMaster);
        var (otherDmJwt, _) = await LoginAsync(otherDmClient, "otherdm@camp.test");

        playerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", playerJwt);
        dmClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", dmJwt);
        otherDmClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherDmJwt);

        using var playerCreate = await playerClient.PostAsJsonAsync("/api/v1/campaigns", new { name = "Forbidden" }, _cancellationToken);
        playerCreate.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using var dmCreate = await dmClient.PostAsJsonAsync("/api/v1/campaigns", new
        {
            name = "Phandelver",
            description = "Lost Mine",
            setting = "Forgotten Realms",
        }, _cancellationToken);
        dmCreate.StatusCode.ShouldBe(HttpStatusCode.Created);

        var detail = await dmCreate.Content.ReadFromJsonAsync<CampaignDetailDto>(_cancellationToken);
        detail.ShouldNotBeNull();
        detail.DungeonMasterUserId.ShouldBe(dmId);
        detail.InviteCode.ShouldNotBeNull();
        InviteCodePattern().IsMatch(detail.InviteCode!).ShouldBeTrue();

        using var otherDmGet = await otherDmClient.GetAsync($"/api/v1/campaigns/{detail.Id}", _cancellationToken);
        otherDmGet.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var otherDmUpdate = await otherDmClient.PutAsJsonAsync($"/api/v1/campaigns/{detail.Id}", new
        {
            name = "Hijacked",
            description = "Nope",
            isActive = true,
        }, _cancellationToken);
        otherDmUpdate.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var otherDmDelete = await otherDmClient.DeleteAsync($"/api/v1/campaigns/{detail.Id}", _cancellationToken);
        otherDmDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var regenerated = await dmClient.PostAsync($"/api/v1/campaigns/{detail.Id}/regenerate-invite", null, _cancellationToken);
        regenerated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var regenDto = await regenerated.Content.ReadFromJsonAsync<RegenerateInviteResponse>(_cancellationToken);
        regenDto!.InviteCode.ShouldNotBe(detail.InviteCode);
    }

    [Fact]
    public async Task Join_checks_invite_character_ownership_and_already_assigned_conflict()
    {
        using var factory = Database.CreateFactory();
        using var dmClient = CreateHttpsClient(factory);
        using var aliceClient = CreateHttpsClient(factory);
        using var bobClient = CreateHttpsClient(factory);
        using var anonClient = CreateHttpsClient(factory);

        await RegisterAndPromoteAsync(factory, dmClient, "dm-join@camp.test", "DmJoin", AppRole.DungeonMaster);
        var (dmJwt, _) = await LoginAsync(dmClient, "dm-join@camp.test");
        var (aliceJwt, aliceId) = await RegisterAsync(aliceClient, "alice-join@camp.test", "AliceJoin");
        var (bobJwt, _) = await RegisterAsync(bobClient, "bob-join@camp.test", "BobJoin");

        dmClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", dmJwt);
        aliceClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", aliceJwt);
        bobClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bobJwt);

        var camp1 = await CreateCampaignAsync(dmClient, "Campaign 1");
        var camp2 = await CreateCampaignAsync(dmClient, "Campaign 2");

        using var anonPreview = await anonClient.GetAsync($"/api/v1/campaigns/invite/{camp1.InviteCode}", _cancellationToken);
        anonPreview.StatusCode.ShouldBe(HttpStatusCode.OK);
        var preview = await anonPreview.Content.ReadFromJsonAsync<CampaignInvitePreviewDto>(_cancellationToken);
        preview!.Name.ShouldBe("Campaign 1");

        var aliceCharId = await CreateCharacterAsync(aliceClient, "Aelar");
        var bobCharId = await CreateCharacterAsync(bobClient, "Brog");

        using var joinWithForeignChar = await aliceClient.PostAsJsonAsync("/api/v1/campaigns/join", new
        {
            inviteCode = camp1.InviteCode,
            characterId = bobCharId,
        }, _cancellationToken);
        joinWithForeignChar.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var aliceJoin = await aliceClient.PostAsJsonAsync("/api/v1/campaigns/join", new
        {
            inviteCode = camp1.InviteCode,
            characterId = aliceCharId,
        }, _cancellationToken);
        aliceJoin.StatusCode.ShouldBe(HttpStatusCode.OK);
        var joinedDto = await aliceJoin.Content.ReadFromJsonAsync<CampaignDetailDto>(_cancellationToken);
        joinedDto!.InviteCode.ShouldBeNull();
        joinedDto.Members.Single(m => m.UserId == aliceId).CharacterId.ShouldBe(aliceCharId);

        using var dmPlayerChars = await dmClient.GetAsync($"/api/v1/campaigns/{camp1.Id}/player-characters", _cancellationToken);
        dmPlayerChars.StatusCode.ShouldBe(HttpStatusCode.OK);
        var chars = await dmPlayerChars.Content.ReadFromJsonAsync<List<CharacterListItemDto>>(_cancellationToken);
        chars!.Single().Id.ShouldBe(aliceCharId);

        using var conflictJoin = await aliceClient.PostAsJsonAsync("/api/v1/campaigns/join", new
        {
            inviteCode = camp2.InviteCode,
            characterId = aliceCharId,
        }, _cancellationToken);
        conflictJoin.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Leaving_or_kicking_member_unlinks_character_and_revokes_dm_access()
    {
        using var factory = Database.CreateFactory();
        using var dmClient = CreateHttpsClient(factory);
        using var aliceClient = CreateHttpsClient(factory);
        using var bobClient = CreateHttpsClient(factory);

        var dmId = await RegisterAndPromoteAsync(factory, dmClient, "dm-leave@camp.test", "DmLeave", AppRole.DungeonMaster);
        var (dmJwt, _) = await LoginAsync(dmClient, "dm-leave@camp.test");
        var (aliceJwt, aliceId) = await RegisterAsync(aliceClient, "alice-leave@camp.test", "AliceLeave");
        var (bobJwt, bobId) = await RegisterAsync(bobClient, "bob-leave@camp.test", "BobLeave");

        dmClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", dmJwt);
        aliceClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", aliceJwt);
        bobClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bobJwt);

        var campaign = await CreateCampaignAsync(dmClient, "Leave Campaign");
        var aliceCharId = await CreateCharacterAsync(aliceClient, "AliceChar");
        var bobCharId = await CreateCharacterAsync(bobClient, "BobChar");

        (await aliceClient.PostAsJsonAsync("/api/v1/campaigns/join", new { inviteCode = campaign.InviteCode, characterId = aliceCharId }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await bobClient.PostAsJsonAsync("/api/v1/campaigns/join", new { inviteCode = campaign.InviteCode, characterId = bobCharId }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await dmClient.GetAsync($"/api/v1/characters/{aliceCharId}", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var aliceTriesKickBob = await aliceClient.DeleteAsync($"/api/v1/campaigns/{campaign.Id}/members/{bobId}", _cancellationToken);
        aliceTriesKickBob.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using var aliceSelfLeave = await aliceClient.DeleteAsync($"/api/v1/campaigns/{campaign.Id}/members/{aliceId}", _cancellationToken);
        aliceSelfLeave.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await dmClient.GetAsync($"/api/v1/characters/{aliceCharId}", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var dmKickSelf = await dmClient.DeleteAsync($"/api/v1/campaigns/{campaign.Id}/members/{dmId}", _cancellationToken);
        dmKickSelf.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var dmKickBob = await dmClient.DeleteAsync($"/api/v1/campaigns/{campaign.Id}/members/{bobId}", _cancellationToken);
        dmKickBob.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await dmClient.GetAsync($"/api/v1/characters/{bobCharId}", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await bobClient.PostAsJsonAsync("/api/v1/campaigns/join", new { inviteCode = campaign.InviteCode, characterId = bobCharId }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        using var bobLeaveAlias = await bobClient.DeleteAsync($"/api/v1/campaigns/{campaign.Id}/membership", _cancellationToken);
        bobLeaveAlias.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await dmClient.GetAsync($"/api/v1/characters/{bobCharId}", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var deleteCampaign = await dmClient.DeleteAsync($"/api/v1/campaigns/{campaign.Id}", _cancellationToken);
        deleteCampaign.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Invite_and_join_endpoints_enforce_join_rate_limit()
    {
        using var factory = Database.CreateFactory()
            .WithSetting("RateLimiting:Join:PermitLimit", "2")
            .WithSetting("RateLimiting:Join:WindowSeconds", "60");
        using var client = CreateHttpsClient(factory);

        for (var i = 0; i < 2; i++)
        {
            using var attempt = await client.GetAsync("/api/v1/campaigns/invite/CARO-MISSING1", _cancellationToken);
            attempt.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var throttled = await client.GetAsync("/api/v1/campaigns/invite/CARO-MISSING1", _cancellationToken);
        throttled.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    private static HttpClient CreateHttpsClient(CarotekaApiFactory factory) =>
        factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

    private async Task<(string Jwt, Guid UserId)> RegisterAsync(HttpClient client, string email, string userName)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName,
            password = "CorrectHorseBattery99!",
            passwordConfirmation = "CorrectHorseBattery99!",
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken);
        return (auth!.AccessToken, auth.UserId);
    }

    private async Task<Guid> RegisterAndPromoteAsync(
        CarotekaApiFactory factory,
        HttpClient client,
        string email,
        string userName,
        AppRole role)
    {
        var (_, userId) = await RegisterAsync(client, email, userName);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.Include(u => u.Roles).SingleAsync(u => u.Id == userId, _cancellationToken);
        user.GrantRole(role);
        await db.SaveChangesAsync(_cancellationToken);
        return userId;
    }

    private async Task<(string Jwt, Guid UserId)> LoginAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "CorrectHorseBattery99!",
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken);
        return (auth!.AccessToken, auth.UserId);
    }

    private async Task<CampaignDetailDto> CreateCampaignAsync(HttpClient dmClient, string name)
    {
        using var response = await dmClient.PostAsJsonAsync("/api/v1/campaigns", new
        {
            name,
            description = "Campaign description",
            setting = "Sword Coast",
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CampaignDetailDto>(_cancellationToken))!;
    }

    private async Task<Guid> CreateCharacterAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/characters", new
        {
            name,
            className = "Rogue",
            raceName = "Elf",
            abilityScores = new { strength = 10, dexterity = 16, constitution = 12, intelligence = 12, wisdom = 10, charisma = 14 },
            maxHitPoints = 9,
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var dto = await response.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken);
        return dto!.Id;
    }

    [GeneratedRegex("^CARO-[0-9A-F]{8}$")]
    private static partial Regex InviteCodePattern();
}
