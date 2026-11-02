using Caroteka.Api.Infrastructure;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Campaigns;

[ApiController]
[Route(ApiRoutes.Prefix + "/campaigns/{campaignId:guid}/dm-notes")]
[Tags("DmNotes")]
public sealed class DmNotesController(DmNoteService service, ICurrentUser currentUser) : ControllerBase
{
    private const string DmOrAdminRoles = $"{AppRoleNames.DungeonMaster},{AppRoleNames.Admin}";

    [HttpGet(Name = "listCampaignDmNotes")]
    [EndpointSummary("List DM notes visible to the caller")]
    [ProducesResponseType<PagedResult<DmNoteDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<PagedResult<DmNoteDto>> List(
        Guid campaignId,
        [FromQuery] DmNotesQuery query,
        CancellationToken cancellationToken) =>
        service.ListAsync(campaignId, RequireUserId(), query, cancellationToken);

    [HttpGet("{noteId:guid}", Name = "getCampaignDmNote")]
    [EndpointSummary("Get a single DM note if visible to the caller")]
    [ProducesResponseType<DmNoteDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<DmNoteDto> GetById(Guid campaignId, Guid noteId, CancellationToken cancellationToken) =>
        service.GetByIdAsync(campaignId, noteId, RequireUserId(), cancellationToken);

    [Authorize(Roles = DmOrAdminRoles)]
    [HttpPost(Name = "createCampaignDmNote")]
    [EndpointSummary("Create a DM note for a campaign")]
    [ProducesResponseType<DmNoteDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<DmNoteDto>> Create(
        Guid campaignId,
        [FromBody] CreateDmNoteRequest request,
        CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(campaignId, RequireUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { campaignId, noteId = created.Id }, created);
    }

    [Authorize(Roles = DmOrAdminRoles)]
    [HttpPut("{noteId:guid}", Name = "updateCampaignDmNote")]
    [EndpointSummary("Update a DM note")]
    [ProducesResponseType<DmNoteDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<DmNoteDto> Update(
        Guid campaignId,
        Guid noteId,
        [FromBody] UpdateDmNoteRequest request,
        CancellationToken cancellationToken) =>
        service.UpdateAsync(campaignId, noteId, RequireUserId(), request, cancellationToken);

    [Authorize(Roles = DmOrAdminRoles)]
    [HttpDelete("{noteId:guid}", Name = "deleteCampaignDmNote")]
    [EndpointSummary("Delete a DM note")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid campaignId, Guid noteId, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(campaignId, noteId, RequireUserId(), cancellationToken);
        return NoContent();
    }

    private Guid RequireUserId() =>
        currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
}
