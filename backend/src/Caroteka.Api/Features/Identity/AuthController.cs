using Caroteka.Api.Infrastructure;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Identity;

[ApiController]
[Route(ApiRoutes.Prefix + "/auth")]
[Tags("Auth")]
public sealed class AuthController(
    Register register,
    Login login,
    GetCurrentUserProfile getProfile,
    ICurrentUser currentUser,
    IOptions<AuthOptions> authOptions) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("register", Name = "register")]
    [EndpointSummary("Register a new Player account")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await register.HandleAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
        AuthCookies.SetRefreshToken(Response, result.RefreshToken, result.RefreshTokenExpiresAt, authOptions.Value);
        return Created($"/{ApiRoutes.Prefix}/auth/me", result.Response);
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("login", Name = "login")]
    [EndpointSummary("Authenticate with email and password")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await login.HandleAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
        AuthCookies.SetRefreshToken(Response, result.RefreshToken, result.RefreshTokenExpiresAt, authOptions.Value);
        return Ok(result.Response);
    }

    [Authorize]
    [HttpGet("me", Name = "getAuthMe")]
    [EndpointSummary("Get the authenticated user profile and roles")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Invalid user subject.");
        return Ok(await getProfile.HandleAsync(userId, cancellationToken));
    }
}
