using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Identity;

public sealed record RefreshRequest(string? RefreshToken = null);

public sealed record LogoutRequest(string? RefreshToken = null);

public sealed class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator() =>
        RuleFor(request => request.RefreshToken)
            .MaximumLength(512)
            .When(request => !string.IsNullOrWhiteSpace(request.RefreshToken));
}

public sealed class LogoutRequestValidator : AbstractValidator<LogoutRequest>
{
    public LogoutRequestValidator() =>
        RuleFor(request => request.RefreshToken)
            .MaximumLength(512)
            .When(request => !string.IsNullOrWhiteSpace(request.RefreshToken));
}

public sealed partial class Refresh(
    ApplicationDbContext db,
    JwtTokenService jwtTokenService,
    IOptions<AuthOptions> authOptions,
    TimeProvider timeProvider,
    ILogger<Refresh> logger)
{
    private const string InvalidTokenMessage = "Invalid or expired refresh token.";

    public async Task<AuthResult> HandleAsync(string? rawToken, string? remoteIp, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            throw new UnauthorizedException(InvalidTokenMessage);
        }

        var tokenHash = RefreshTokenCodec.Hash(rawToken);
        var now = timeProvider.GetUtcNow();
        var clientIp = remoteIp ?? "unknown";

        var ownerId = await db.RefreshTokens
            .AsNoTracking()
            .Where(token => token.TokenHash == tokenHash)
            .Select(token => (Guid?)token.UserId)
            .SingleOrDefaultAsync(cancellationToken);

        if (ownerId is null)
        {
            throw new UnauthorizedException(InvalidTokenMessage);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Password/email changes and role revocations update the users row before revoking refresh tokens. Taking a
        // share lock on it first means either their revocation is committed before the token row is read below, or
        // they wait for this rotation to commit and then revoke the token it inserts.
        await db.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM users WHERE id = {ownerId.Value} FOR SHARE")
            .ToListAsync(cancellationToken);

        var existing = await db.RefreshTokens
            .Include(token => token.User)
            .ThenInclude(user => user.Roles)
            .SingleOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

        if (existing is null)
        {
            throw new UnauthorizedException(InvalidTokenMessage);
        }

        if (existing.RevokedAt is not null)
        {
            await db.RefreshTokens
                .Where(token => token.FamilyId == existing.FamilyId && token.RevokedAt == null)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(token => token.RevokedAt, now)
                        .SetProperty(token => token.RevokedReason, "TokenReuseDetected"),
                    cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            LogTokenReuse(logger, existing.UserId, existing.FamilyId, clientIp);
            throw new UnauthorizedException(InvalidTokenMessage);
        }

        if (existing.ExpiresAt <= now || existing.FamilyExpiresAt <= now)
        {
            throw new UnauthorizedException(InvalidTokenMessage);
        }

        var rawNextToken = RefreshTokenCodec.Generate();
        var candidateExpiry = now.AddDays(authOptions.Value.RefreshTokenDays);
        var nextExpiresAt = candidateExpiry < existing.FamilyExpiresAt ? candidateExpiry : existing.FamilyExpiresAt;

        var nextToken = RefreshToken.Issue(
            existing.UserId,
            RefreshTokenCodec.Hash(rawNextToken),
            existing.FamilyId,
            now,
            nextExpiresAt,
            existing.FamilyExpiresAt);

        db.RefreshTokens.Add(nextToken);
        await db.SaveChangesAsync(cancellationToken);

        // Atomic update ensures only one concurrent refresh can consume this token.
        var updated = await db.RefreshTokens
            .Where(token => token.Id == existing.Id && token.RevokedAt == null)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(token => token.RevokedAt, now)
                    .SetProperty(token => token.RevokedReason, "Rotated")
                    .SetProperty(token => token.ReplacedById, nextToken.Id),
                cancellationToken);

        if (updated == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            LogConcurrentRefresh(logger, existing.UserId, existing.FamilyId, clientIp);
            throw new UnauthorizedException(InvalidTokenMessage);
        }

        await transaction.CommitAsync(cancellationToken);

        var user = existing.User;
        var roles = user.Roles.Select(assignment => assignment.Role.ToString()).Order(StringComparer.Ordinal).ToList();
        var (accessToken, accessExpiresAt) = jwtTokenService.CreateAccessToken(user, roles);

        var response = new AuthResponse
        {
            AccessToken = accessToken,
            AccessTokenExpiresAt = accessExpiresAt,
            UserId = user.Id,
            UserName = user.UserName,
            Email = user.Email,
            AvatarUrl = user.AvatarUrl,
            Roles = roles,
        };

        return new AuthResult(response, rawNextToken, nextExpiresAt);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token reuse detected for user {UserId}, family {FamilyId} from {RemoteIp}")]
    private static partial void LogTokenReuse(ILogger logger, Guid userId, Guid familyId, string remoteIp);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Concurrent refresh lost race for user {UserId}, family {FamilyId} from {RemoteIp}")]
    private static partial void LogConcurrentRefresh(ILogger logger, Guid userId, Guid familyId, string remoteIp);
}
