using Caroteka.Api.Infrastructure;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Homebrew;

[Authorize]
[ApiController]
[Route(ApiRoutes.Prefix + "/homebrew/spells")]
[Tags("Homebrew")]
public sealed class CustomSpellsController(CustomSpellService service, ICurrentUser currentUser) : ControllerBase
{
    private const int PayloadLimitBytes = 64 * 1024;

    [HttpGet(Name = "listCustomSpells")]
    [EndpointSummary("List the current user's custom spells")]
    [EndpointDescription("Ordered by name and not paged; a user can have at most 500 custom spells.")]
    [ProducesResponseType<List<CustomSpellDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public Task<List<CustomSpellDto>> List(CancellationToken cancellationToken) =>
        service.ListAsync(RequireUserId(), cancellationToken);

    [HttpGet("{id:guid}", Name = "getCustomSpell")]
    [EndpointSummary("Get one of the current user's custom spells")]
    [ProducesResponseType<CustomSpellDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<CustomSpellDto> Get(Guid id, CancellationToken cancellationToken) =>
        service.GetAsync(id, RequireUserId(), cancellationToken);

    [RequestSizeLimit(PayloadLimitBytes)]
    [HttpPost(Name = "createCustomSpell")]
    [EndpointSummary("Create a custom spell")]
    [ProducesResponseType<CustomSpellDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<CustomSpellDto>> Create(
        [FromBody] SaveCustomSpellRequest request,
        CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(RequireUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [RequestSizeLimit(PayloadLimitBytes)]
    [HttpPut("{id:guid}", Name = "updateCustomSpell")]
    [EndpointSummary("Update a custom spell")]
    [ProducesResponseType<CustomSpellDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CustomSpellDto> Update(
        Guid id,
        [FromBody] SaveCustomSpellRequest request,
        CancellationToken cancellationToken) =>
        service.UpdateAsync(id, RequireUserId(), request, cancellationToken);

    [HttpDelete("{id:guid}", Name = "deleteCustomSpell")]
    [EndpointSummary("Delete a custom spell")]
    [EndpointDescription("The spell is removed from every spellbook; characters that reference it keep their own copy of its name and level.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, RequireUserId(), cancellationToken);
        return NoContent();
    }

    private Guid RequireUserId() =>
        currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
}
