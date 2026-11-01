using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Api.Features.Campaigns;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Campaigns;

public class DmNotesEndpointsTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Visibility_filters_notes_strictly_between_dm_targeted_player_teammate_and_outsider()
    {
        using var factory = Database.CreateFactory();
        using var dmClient = CreateHttpsClient(factory);
        using var otherDmClient = CreateHttpsClient(factory);
        using var aliceClient = CreateHttpsClient(factory);
        using var bobClient = CreateHttpsClient(factory);
        using var outsiderClient = CreateHttpsClient(factory);

        await RegisterAndPromoteAsync(factory, dmClient, "dm-notes@camp.test", "DmNotes", AppRole.DungeonMaster);
        var (dmJwt, _) = await LoginAsync(dmClient, "dm-notes@camp.test");
        await RegisterAndPromoteAsync(factory, otherDmClient, "otherdm-notes@camp.test", "OtherDmNotes", AppRole.DungeonMaster);
        var (otherDmJwt, _) = await LoginAsync(otherDmClient, "otherdm-notes@camp.test");
        var (aliceJwt, aliceId) = await RegisterAsync(aliceClient, "alice-notes@camp.test", "AliceNotes");
        var (bobJwt, bobId) = await RegisterAsync(bobClient, "bob-notes@camp.test", "BobNotes");
        var (outsiderJwt, outsiderId) = await RegisterAsync(outsiderClient, "outsider-notes@camp.test", "OutsiderNotes");

        dmClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", dmJwt);
        otherDmClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherDmJwt);
        aliceClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", aliceJwt);
        bobClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bobJwt);
        outsiderClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", outsiderJwt);

        var campaign = await CreateCampaignAsync(dmClient, "Secrets of Waterdeep");
        (await aliceClient.PostAsJsonAsync("/api/v1/campaigns/join", new { inviteCode = campaign.InviteCode }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await bobClient.PostAsJsonAsync("/api/v1/campaigns/join", new { inviteCode = campaign.InviteCode }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var baseUrl = $"/api/v1/campaigns/{campaign.Id}/dm-notes";

        var dmOnly = await CreateNoteAsync(dmClient, baseUrl, "BBEG Plan", "DmOnly", null);
        var sharedForAlice = await CreateNoteAsync(dmClient, baseUrl, "Whisper to Alice", "Shared", aliceId);
        sharedForAlice.Visibility.ShouldBe("SharedWithPlayer");
        sharedForAlice.SharedWithUserId.ShouldBe(aliceId);

        var sharedPublicAlias = await CreateNoteAsync(dmClient, baseUrl, "Town Rumors", "Shared", null);
        sharedPublicAlias.Visibility.ShouldBe("Public");
        sharedPublicAlias.SharedWithUserId.ShouldBeNull();

        using var nonMemberTarget = await dmClient.PostAsJsonAsync(baseUrl, new
        {
            title = "Invalid Target",
            content = "Nope",
            visibility = "SharedWithPlayer",
            sharedWithUserId = outsiderId,
        }, _cancellationToken);
        nonMemberTarget.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var missingTarget = await dmClient.PostAsJsonAsync(baseUrl, new
        {
            title = "Missing Target",
            content = "Nope",
            visibility = "SharedWithPlayer",
        }, _cancellationToken);
        missingTarget.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        (await ListNoteIdsAsync(dmClient, baseUrl)).ShouldBe([sharedPublicAlias.Id, sharedForAlice.Id, dmOnly.Id]);
        (await ListNoteIdsAsync(aliceClient, baseUrl)).ShouldBe([sharedPublicAlias.Id, sharedForAlice.Id]);
        (await ListNoteIdsAsync(bobClient, baseUrl)).ShouldBe([sharedPublicAlias.Id]);

        (await aliceClient.GetAsync($"{baseUrl}/{dmOnly.Id}", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bobClient.GetAsync($"{baseUrl}/{sharedForAlice.Id}", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await outsiderClient.GetAsync(baseUrl, _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await otherDmClient.GetAsync(baseUrl, _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await otherDmClient.PostAsJsonAsync(baseUrl, new { title = "X", content = "Y", visibility = "DmOnly" }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await aliceClient.PostAsJsonAsync(baseUrl, new { title = "X", content = "Y", visibility = "Public" }, _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using var update = await dmClient.PutAsJsonAsync($"{baseUrl}/{sharedForAlice.Id}", new
        {
            title = "Whisper Reverted",
            content = "Now secret",
            visibility = "DmOnly",
        }, _cancellationToken);
        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updatedDto = await update.Content.ReadFromJsonAsync<DmNoteDto>(_cancellationToken);
        updatedDto!.Visibility.ShouldBe("DmOnly");
        updatedDto.SharedWithUserId.ShouldBeNull();

        (await aliceClient.GetAsync($"{baseUrl}/{sharedForAlice.Id}", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await dmClient.DeleteAsync($"/api/v1/campaigns/{campaign.Id}/members/{bobId}", _cancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await bobClient.GetAsync($"{baseUrl}/{sharedPublicAlias.Id}", _cancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var deleteNote = await dmClient.DeleteAsync($"{baseUrl}/{dmOnly.Id}", _cancellationToken);
        deleteNote.StatusCode.ShouldBe(HttpStatusCode.NoContent);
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

    private async Task RegisterAndPromoteAsync(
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
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CampaignDetailDto>(_cancellationToken))!;
    }

    private async Task<DmNoteDto> CreateNoteAsync(
        HttpClient dmClient,
        string baseUrl,
        string title,
        string visibility,
        Guid? sharedWithUserId)
    {
        using var response = await dmClient.PostAsJsonAsync(baseUrl, new
        {
            title,
            content = "Detailed note body.",
            visibility,
            sharedWithUserId,
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<DmNoteDto>(_cancellationToken))!;
    }

    private async Task<List<Guid>> ListNoteIdsAsync(HttpClient client, string baseUrl)
    {
        using var response = await client.GetAsync(baseUrl, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(_cancellationToken), cancellationToken: _cancellationToken);
        return doc.RootElement.GetProperty("items")
            .EnumerateArray()
            .Select(e => e.GetProperty("id").GetGuid())
            .ToList();
    }
}
