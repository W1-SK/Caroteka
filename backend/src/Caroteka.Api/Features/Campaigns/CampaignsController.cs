using Caroteka.Api.Features.Characters;
using Caroteka.Api.Infrastructure;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Caroteka.Api.Features.Campaigns;

[ApiController]
[Route(ApiRoutes.Prefix + "/campaigns")]
[Tags("Campaigns")]
public sealed class CampaignsController(CampaignService service, ICurrentUser currentUser) : ControllerBase
{
    private const string DmOrAdminRoles = $"{AppRoleNames.DungeonMaster},{AppRoleNames.Admin}";

    [HttpGet(Name = "listMyCampaigns")]
    [EndpointSummary("List campaigns where the caller is DM or member")]
    [ProducesResponseType<PagedResult<CampaignListItemDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<PagedResult<CampaignListItemDto>> List(
        [FromQuery] CampaignsQuery query,
        CancellationToken cancellationToken) =>
        service.ListAsync(RequireUserId(), query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getCampaign")]
    [EndpointSummary("Get campaign details")]
    [ProducesResponseType<CampaignDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<CampaignDetailDto> GetById(Guid id, CancellationToken cancellationToken) =>
        service.GetByIdAsync(id, RequireUserId(), cancellationToken);

    [Authorize(Roles = DmOrAdminRoles)]
    [HttpGet("{id:guid}/player-characters", Name = "listCampaignPlayerCharacters")]
    [EndpointSummary("List player characters linked to a campaign (DM only)")]
    [ProducesResponseType<IReadOnlyList<CharacterListItemDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IReadOnlyList<CharacterListItemDto>> GetPlayerCharacters(Guid id, CancellationToken cancellationToken) =>
        service.GetPlayerCharactersAsync(id, RequireUserId(), cancellationToken);

    [Authorize(Roles = DmOrAdminRoles)]
    [HttpPost(Name = "createCampaign")]
    [EndpointSummary("Create a new campaign")]
    [ProducesResponseType<CampaignDetailDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<CampaignDetailDto>> Create(
        [FromBody] CreateCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(RequireUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [Authorize(Roles = DmOrAdminRoles)]
    [HttpPut("{id:guid}", Name = "updateCampaign")]
    [EndpointSummary("Update an existing campaign")]
    [ProducesResponseType<CampaignDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CampaignDetailDto> Update(
        Guid id,
        [FromBody] UpdateCampaignRequest request,
        CancellationToken cancellationToken) =>
        service.UpdateAsync(id, RequireUserId(), request, cancellationToken);

    [Authorize(Roles = DmOrAdminRoles)]
    [HttpDelete("{id:guid}", Name = "deleteCampaign")]
    [EndpointSummary("Delete a campaign and detach player characters")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, RequireUserId(), cancellationToken);
        return NoContent();
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Join)]
    [HttpGet("invite/{code}", Name = "getCampaignInvitePreview")]
    [EndpointSummary("Preview campaign invite details")]
    [ProducesResponseType<CampaignInvitePreviewDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public Task<CampaignInvitePreviewDto> GetInvitePreview(string code, CancellationToken cancellationToken) =>
        service.GetInvitePreviewAsync(code, cancellationToken);

    [EnableRateLimiting(RateLimitPolicies.Join)]
    [HttpPost("join", Name = "joinCampaign")]
    [EndpointSummary("Join an active campaign using an invite code")]
    [ProducesResponseType<CampaignDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public Task<CampaignDetailDto> Join([FromBody] JoinCampaignRequest request, CancellationToken cancellationToken) =>
        service.JoinAsync(RequireUserId(), request, cancellationToken);

    [HttpGet("{id:guid}/members", Name = "listCampaignMembers")]
    [EndpointSummary("List campaign members")]
    [ProducesResponseType<IReadOnlyList<CampaignMemberDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IReadOnlyList<CampaignMemberDto>> GetMembers(Guid id, CancellationToken cancellationToken) =>
        service.GetMembersAsync(id, RequireUserId(), cancellationToken);

    [Authorize(Roles = DmOrAdminRoles)]
    [HttpPost("{id:guid}/regenerate-invite", Name = "regenerateCampaignInvite")]
    [EndpointSummary("Regenerate the campaign invite code")]
    [ProducesResponseType<RegenerateInviteResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<RegenerateInviteResponse> RegenerateInvite(Guid id, CancellationToken cancellationToken) =>
        service.RegenerateInviteCodeAsync(id, RequireUserId(), cancellationToken);

    [HttpDelete("{id:guid}/members/{userId:guid}", Name = "removeCampaignMember")]
    [EndpointSummary("Remove a member from a campaign (DM kick or player self-leave)")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<IActionResult> RemoveMember(Guid id, Guid userId, CancellationToken cancellationToken)
    {
        await service.RemoveMemberAsync(id, userId, RequireUserId(), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/membership", Name = "leaveCampaign")]
    [EndpointSummary("Leave a campaign as the current member")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<IActionResult> Leave(Guid id, CancellationToken cancellationToken)
    {
        var callerId = RequireUserId();
        await service.RemoveMemberAsync(id, callerId, callerId, cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}/membership/dm-stat-edits", Name = "updateCampaignDmStatEdits")]
    [EndpointSummary("Allow or forbid the campaign DM to change the hit points of the caller's character")]
    [EndpointDescription("Only for the caller's own Player membership. Not a member: 404. DungeonMaster or Spectator membership: 422.")]
    [ProducesResponseType<CampaignMemberDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CampaignMemberDto> UpdateDmStatEdits(Guid id, [FromBody] UpdateDmStatEditsRequest request, CancellationToken cancellationToken) =>
        service.SetDmStatEditsAsync(id, RequireUserId(), request.AllowsDmStatEdits!.Value, cancellationToken);

    private Guid RequireUserId() =>
        currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
}
