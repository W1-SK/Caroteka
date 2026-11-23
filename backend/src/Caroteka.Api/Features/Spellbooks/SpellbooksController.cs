using Caroteka.Api.Infrastructure;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Spellbooks;

[Authorize]
[ApiController]
[Route(ApiRoutes.Prefix + "/spellbooks")]
[Tags("Spellbooks")]
public sealed class SpellbooksController(SpellbookService service, ICurrentUser currentUser) : ControllerBase
{
    private const int PayloadLimitBytes = 256 * 1024;

    [HttpGet(Name = "listSpellbooks")]
    [EndpointSummary("List the current user's spellbooks")]
    [EndpointDescription("Most recently updated first and not paged; a user can have at most 50 spellbooks.")]
    [ProducesResponseType<List<SpellbookDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public Task<List<SpellbookDto>> List(CancellationToken cancellationToken) =>
        service.ListAsync(RequireUserId(), cancellationToken);

    [HttpGet("{id:guid}", Name = "getSpellbook")]
    [EndpointSummary("Get one of the current user's spellbooks")]
    [ProducesResponseType<SpellbookDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<SpellbookDto> Get(Guid id, CancellationToken cancellationToken) =>
        service.GetAsync(id, RequireUserId(), cancellationToken);

    [RequestSizeLimit(PayloadLimitBytes)]
    [HttpPost(Name = "createSpellbook")]
    [EndpointSummary("Create a spellbook")]
    [ProducesResponseType<SpellbookDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<SpellbookDto>> Create(
        [FromBody] SaveSpellbookRequest request,
        CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(RequireUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [RequestSizeLimit(PayloadLimitBytes)]
    [HttpPut("{id:guid}", Name = "updateSpellbook")]
    [EndpointSummary("Replace a spellbook's title, character and spell list")]
    [ProducesResponseType<SpellbookDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<SpellbookDto> Update(
        Guid id,
        [FromBody] SaveSpellbookRequest request,
        CancellationToken cancellationToken) =>
        service.UpdateAsync(id, RequireUserId(), request, cancellationToken);

    [HttpDelete("{id:guid}", Name = "deleteSpellbook")]
    [EndpointSummary("Delete a spellbook")]
    [EndpointDescription("Custom spells in the book are not deleted.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, RequireUserId(), cancellationToken);
        return NoContent();
    }

    private Guid RequireUserId() =>
        currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
}
