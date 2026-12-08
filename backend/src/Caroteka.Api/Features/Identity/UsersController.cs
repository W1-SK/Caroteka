using Caroteka.Api.Infrastructure;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Caroteka.Api.Features.Identity;

[ApiController]
[Authorize]
[Route(ApiRoutes.Prefix + "/users")]
[Tags("Users")]
public sealed class UsersController(
    GetCurrentUserProfile getProfile,
    UpdateProfile updateProfile,
    ChangePassword changePassword,
    ChangeEmail changeEmail,
    ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("me", Name = "getCurrentUser")]
    [EndpointSummary("Get the authenticated user profile")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<UserProfileDto>> GetMe(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
        return Ok(await getProfile.HandleAsync(userId, cancellationToken));
    }

    [HttpPut("me", Name = "updateCurrentUserProfile")]
    [EndpointSummary("Update the authenticated user profile")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<UserProfileDto>> UpdateMe([FromBody] UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
        return Ok(await updateProfile.HandleAsync(userId, request, cancellationToken));
    }

    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPut("me/password", Name = "changePassword")]
    [EndpointSummary("Change the authenticated user's password and invalidate all access and refresh tokens")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> UpdatePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
        await changePassword.HandleAsync(userId, request, cancellationToken);
        return NoContent();
    }

    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPut("me/email", Name = "changeEmail")]
    [EndpointSummary("Change the authenticated user's email address and invalidate all access and refresh tokens")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<UserProfileDto>> UpdateEmail([FromBody] ChangeEmailRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
        return Ok(await changeEmail.HandleAsync(userId, request, cancellationToken));
    }
}
