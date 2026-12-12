using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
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

public class DmStatEditsEndpointTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Player_consent_toggles_whether_the_dm_can_change_character_hit_points()
    {
        using var factory = Database.CreateFactory();
        var (dm, player, campaignId, characterId) = await SetUpCampaignWithPlayerAsync(factory);

        using (var granted = await SetConsentAsync(player, campaignId, true))
        {
            granted.StatusCode.ShouldBe(HttpStatusCode.OK);
            var member = (await granted.Content.ReadFromJsonAsync<CampaignMemberDto>(_cancellationToken))!;
            member.AllowsDmStatEdits.ShouldBeTrue();
            member.MemberRole.ShouldBe("Player");
            member.UserName.ShouldBe("Sam");
            member.CharacterId.ShouldBe(characterId);
        }

        using (var dmEdit = await PatchHitPointsAsync(dm, characterId, 3))
        {
            dmEdit.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await dmEdit.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken))!.CurrentHitPoints.ShouldBe(3);
        }

        using (var revoked = await SetConsentAsync(player, campaignId, false))
        {
            revoked.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await revoked.Content.ReadFromJsonAsync<CampaignMemberDto>(_cancellationToken))!.AllowsDmStatEdits.ShouldBeFalse();
        }

        using (var dmEdit = await PatchHitPointsAsync(dm, characterId, 1))
        {
            dmEdit.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Characters.SingleAsync(c => c.Id == characterId, _cancellationToken)).CurrentHitPoints.ShouldBe(3);
    }

    [Fact]
    public async Task Non_member_and_unknown_campaign_get_404()
    {
        using var factory = Database.CreateFactory();
        var (_, _, campaignId, _) = await SetUpCampaignWithPlayerAsync(factory);
        var outsider = CreateHttpsClient(factory);
        outsider.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await RegisterAsync(outsider, "merry@shire.test", "Merry")).Jwt);

        using var foreign = await SetConsentAsync(outsider, campaignId, true);
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var unknown = await SetConsentAsync(outsider, Guid.CreateVersion7(), true);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Dm_cannot_change_consent_on_their_own_membership(bool allows)
    {
        using var factory = Database.CreateFactory();
        var (dm, _, campaignId, _) = await SetUpCampaignWithPlayerAsync(factory);

        using var response = await SetConsentAsync(dm, campaignId, allows);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ProblemJson.ReadAsync(response)).GetProperty("detail").GetString().ShouldNotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "allowsDmStatEdits": null }""")]
    public async Task Missing_or_null_flag_is_rejected_with_422(string body)
    {
        using var factory = Database.CreateFactory();
        var (_, player, campaignId, _) = await SetUpCampaignWithPlayerAsync(factory);

        using var response = await player.PutAsync(
            $"/api/v1/campaigns/{campaignId}/membership/dm-stat-edits",
            new StringContent(body, Encoding.UTF8, "application/json"),
            _cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ProblemJson.ReadAsync(response)).GetProperty("errors").TryGetProperty("allowsDmStatEdits", out _).ShouldBeTrue();
    }

    private async Task<(HttpClient Dm, HttpClient Player, Guid CampaignId, Guid CharacterId)> SetUpCampaignWithPlayerAsync(CarotekaApiFactory factory)
    {
        var dm = CreateHttpsClient(factory);
        var (dmJwt, dmId) = await RegisterAsync(dm, "frodo@shire.test", "Frodo");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var user = await db.Users.Include(u => u.Roles).SingleAsync(u => u.Id == dmId, _cancellationToken);
            user.GrantRole(AppRole.DungeonMaster);
            await db.SaveChangesAsync(_cancellationToken);
        }

        dm.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", dmJwt);
        using var created = await dm.PostAsJsonAsync("/api/v1/campaigns", new { name = "Fellowship", description = "Road trip" }, _cancellationToken);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var campaign = (await created.Content.ReadFromJsonAsync<CampaignDetailDto>(_cancellationToken))!;

        var player = CreateHttpsClient(factory);
        player.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await RegisterAsync(player, "sam@shire.test", "Sam")).Jwt);
        using var character = await player.PostAsJsonAsync("/api/v1/characters", new
        {
            name = "Samwise",
            className = "Fighter",
            raceName = "Halfling",
            abilityScores = new { strength = 14, dexterity = 12, constitution = 14, intelligence = 10, wisdom = 12, charisma = 10 },
            maxHitPoints = 12,
        }, _cancellationToken);
        character.StatusCode.ShouldBe(HttpStatusCode.Created);
        var characterId = (await character.Content.ReadFromJsonAsync<CharacterDetailDto>(_cancellationToken))!.Id;

        using var joined = await player.PostAsJsonAsync("/api/v1/campaigns/join", new { inviteCode = campaign.InviteCode, characterId }, _cancellationToken);
        joined.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (dm, player, campaign.Id, characterId);
    }

    private Task<HttpResponseMessage> SetConsentAsync(HttpClient client, Guid campaignId, bool allows) =>
        client.PutAsJsonAsync($"/api/v1/campaigns/{campaignId}/membership/dm-stat-edits", new { allowsDmStatEdits = allows }, _cancellationToken);

    private Task<HttpResponseMessage> PatchHitPointsAsync(HttpClient client, Guid characterId, int currentHitPoints) =>
        client.PatchAsJsonAsync($"/api/v1/characters/{characterId}/hit-points", new { currentHitPoints, temporaryHitPoints = 0 }, _cancellationToken);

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
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken))!;
        return (auth.AccessToken, auth.UserId);
    }
}
