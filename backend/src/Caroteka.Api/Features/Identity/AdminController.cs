using Caroteka.Api.Infrastructure;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Identity;

[ApiController]
[Authorize(Roles = AppRoleNames.Admin)]
[Route(ApiRoutes.Prefix + "/admin/users")]
[Tags("Admin")]
public sealed class AdminController(AdminUsers adminUsers, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet(Name = "listAdminUsers")]
    [EndpointSummary("List registered users with search and paging")]
    [ProducesResponseType<PagedResult<AdminUserDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<PagedResult<AdminUserDto>> List([FromQuery] AdminUsersQuery query, CancellationToken cancellationToken) =>
        adminUsers.ListAsync(query, cancellationToken);

    [HttpPut("{id:guid}/roles/{role}", Name = "grantUserRole")]
    [EndpointSummary("Grant a role to a user")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<AdminUserDto>> GrantRole(Guid id, string role, CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
        return Ok(await adminUsers.GrantRoleAsync(callerId, id, role, cancellationToken));
    }

    [HttpDelete("{id:guid}/roles/{role}", Name = "revokeUserRole")]
    [EndpointSummary("Revoke a role from a user")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<AdminUserDto>> RevokeRole(Guid id, string role, CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
        return Ok(await adminUsers.RevokeRoleAsync(callerId, id, role, cancellationToken));
    }
}
