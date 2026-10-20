namespace Caroteka.Api.Features.Identity;

public sealed record AuthResponse
{
    public required string AccessToken { get; init; }

    public required DateTimeOffset AccessTokenExpiresAt { get; init; }

    public required Guid UserId { get; init; }

    public required string UserName { get; init; }

    public required string Email { get; init; }

    public string? AvatarUrl { get; init; }

    public required IReadOnlyList<string> Roles { get; init; }
}

public sealed record AuthResult(AuthResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

public sealed record UserProfileDto
{
    public required Guid Id { get; init; }

    public required string UserName { get; init; }

    public required string Email { get; init; }

    public string? AvatarUrl { get; init; }

    public required IReadOnlyList<string> Roles { get; init; }
}
