using Caroteka.Api.Infrastructure;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.OpenApi;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Characters;

[ApiController]
[Route(ApiRoutes.Prefix + "/characters")]
[Tags("Characters")]
public sealed class CharactersController(CharacterService service, ICurrentUser currentUser) : ControllerBase
{
    private const int PayloadLimitBytes = 512 * 1024;

    [HttpGet(Name = "listMyCharacters")]
    [EndpointSummary("List characters owned by the current user")]
    [ProducesResponseType<PagedResult<CharacterListItemDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<PagedResult<CharacterListItemDto>> List(
        [FromQuery] CharactersQuery query,
        CancellationToken cancellationToken) =>
        service.ListAsync(RequireUserId(), query, cancellationToken);

    [AllowAnonymous]
    [DocumentedOptionalAuthentication]
    [HttpGet("{id:guid}", Name = "getCharacter")]
    [EndpointSummary("Get character details")]
    [ProducesResponseType<CharacterDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<CharacterDetailDto> GetById(Guid id, CancellationToken cancellationToken) =>
        service.GetByIdAsync(id, currentUser.UserId, cancellationToken);

    [RequestSizeLimit(PayloadLimitBytes)]
    [HttpPost(Name = "createCharacter")]
    [EndpointSummary("Create a new character")]
    [ProducesResponseType<CharacterDetailDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<CharacterDetailDto>> Create(
        [FromBody] CreateCharacterRequest request,
        CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(RequireUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [RequestSizeLimit(PayloadLimitBytes)]
    [HttpPut("{id:guid}", Name = "updateCharacterProfile")]
    [EndpointSummary("Update character profile, visibility, sheet data, inventory and spellbook")]
    [ProducesResponseType<CharacterDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CharacterDetailDto> UpdateProfile(
        Guid id,
        [FromBody] UpdateCharacterProfileRequest request,
        CancellationToken cancellationToken) =>
        service.UpdateProfileAsync(id, RequireUserId(), request, cancellationToken);

    [HttpPost("{id:guid}/level-up", Name = "levelUpCharacter")]
    [EndpointSummary("Level up a character and increase max hit points")]
    [ProducesResponseType<CharacterDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CharacterDetailDto> LevelUp(
        Guid id,
        [FromBody] LevelUpCharacterRequest request,
        CancellationToken cancellationToken) =>
        service.LevelUpAsync(id, RequireUserId(), request, cancellationToken);

    [HttpPut("{id:guid}/mechanics", Name = "replaceCharacterMechanics")]
    [HttpPatch("{id:guid}/mechanics", Name = "updateCharacterMechanics")]
    [EndpointSummary("Update character combat mechanics and experience")]
    [ProducesResponseType<CharacterDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CharacterDetailDto> UpdateMechanics(
        Guid id,
        [FromBody] UpdateCharacterMechanicsRequest request,
        CancellationToken cancellationToken) =>
        service.UpdateMechanicsAsync(id, RequireUserId(), request, cancellationToken);

    [HttpPut("{id:guid}/ability-scores", Name = "updateCharacterAbilityScores")]
    [EndpointSummary("Replace all six ability scores of a character")]
    [ProducesResponseType<CharacterDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CharacterDetailDto> UpdateAbilityScores(
        Guid id,
        [FromBody] AbilityScoresDto request,
        CancellationToken cancellationToken) =>
        service.UpdateAbilityScoresAsync(id, RequireUserId(), request, cancellationToken);

    [RequestSizeLimit(PayloadLimitBytes)]
    [HttpPatch("{id:guid}/inventory", Name = "updateCharacterInventory")]
    [EndpointSummary("Update character inventory and currency")]
    [ProducesResponseType<CharacterDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CharacterDetailDto> UpdateInventory(
        Guid id,
        [FromBody] InventoryDataDto request,
        CancellationToken cancellationToken) =>
        service.UpdateInventoryAsync(id, RequireUserId(), request, cancellationToken);

    [RequestSizeLimit(PayloadLimitBytes)]
    [HttpPatch("{id:guid}/spells", Name = "updateCharacterSpellbook")]
    [EndpointSummary("Update character spellbook and spell slots")]
    [ProducesResponseType<CharacterDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CharacterDetailDto> UpdateSpellbook(
        Guid id,
        [FromBody] SpellbookDataDto request,
        CancellationToken cancellationToken) =>
        service.UpdateSpellbookAsync(id, RequireUserId(), request, cancellationToken);

    [HttpPatch("{id:guid}/hit-points", Name = "updateCharacterHitPoints")]
    [EndpointSummary("Update current/temporary hit points and death saves")]
    [ProducesResponseType<CharacterDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<CharacterDetailDto> UpdateHitPoints(
        Guid id,
        [FromBody] UpdateHitPointsRequest request,
        CancellationToken cancellationToken) =>
        service.UpdateHitPointsAsync(id, RequireUserId(), request, cancellationToken);

    [HttpDelete("{id:guid}", Name = "deleteCharacter")]
    [EndpointSummary("Delete a character")]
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
