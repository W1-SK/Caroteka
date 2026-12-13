using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Identity;

public sealed record LoginRequest(string Email, string Password);

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(User.EmailMaxLength);

        RuleFor(request => request.Password)
            .NotEmpty()
            .MaximumLength(128);
    }
}

public sealed partial class Login(
    ApplicationDbContext db,
    PasswordHasher passwordHasher,
    JwtTokenService jwtTokenService,
    IOptions<AuthOptions> authOptions,
    TimeProvider timeProvider,
    ILogger<Login> logger)
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";

    public async Task<AuthResult> HandleAsync(LoginRequest request, string? remoteIp, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users
            .Include(candidate => candidate.Roles)
            .SingleOrDefaultAsync(candidate => candidate.NormalizedEmail == normalizedEmail, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var clientIp = remoteIp ?? "unknown";

        if (user is null)
        {
            await passwordHasher.VerifyDummyAsync(request.Password, cancellationToken);
            LogFailedLogin(logger, null, "UnknownEmail", clientIp);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        if (user.IsLockedOut(now))
        {
            await passwordHasher.VerifyDummyAsync(request.Password, cancellationToken);
            LogFailedLogin(logger, user.Id, "LockedOut", clientIp);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        var settings = authOptions.Value;

        if (!await passwordHasher.VerifyAsync(request.Password, user.PasswordHash, cancellationToken))
        {
            var lockedOut = await RegisterFailedLoginAsync(user.Id, now, settings, cancellationToken);
            LogFailedLogin(logger, user.Id, lockedOut ? "LockedOutTriggered" : "BadPassword", clientIp);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        var upgradedHash = passwordHasher.NeedsRehash(user.PasswordHash)
            ? await passwordHasher.HashAsync(request.Password, cancellationToken)
            : null;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // A password change, email change or role revocation updates this row before it revokes refresh tokens.
        // Holding the row lock until our token is inserted means that revocation either already committed (and the
        // stamp differs) or runs after us and sees the new token. FOR NO KEY UPDATE rather than FOR SHARE because
        // this transaction may update the row itself; two logins upgrading shared locks would deadlock.
        var locked = await db.Database
            .SqlQuery<LockedUserState>(
                $"SELECT security_stamp, lockout_end FROM users WHERE id = {user.Id} FOR NO KEY UPDATE")
            .ToListAsync(cancellationToken);

        if (locked.Count == 0 || locked[0].SecurityStamp != user.SecurityStamp)
        {
            LogFailedLogin(logger, user.Id, "CredentialsChanged", clientIp);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        // The lockout check above used the row as read before the password was verified; wrong passwords of the same
        // burst may have locked the account since then, so a correct guess queued behind them must not get in.
        if (locked[0].LockoutEnd is { } lockoutEnd && lockoutEnd > now)
        {
            LogFailedLogin(logger, user.Id, "LockedOut", clientIp);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        // An unchanged stamp means an unchanged password, so the rehash cannot overwrite a concurrent change.
        if (upgradedHash is not null)
        {
            user.UpgradePasswordHash(upgradedHash);
        }

        // Written explicitly: the tracked snapshot may predate failures counted while this request waited for the
        // row lock, so change detection could see "already 0" and skip the reset.
        await db.Users
            .Where(candidate => candidate.Id == user.Id)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(candidate => candidate.FailedLoginCount, 0)
                    .SetProperty(candidate => candidate.LockoutEnd, (DateTimeOffset?)null),
                cancellationToken);

        var rawRefreshToken = RefreshTokenCodec.Generate();
        var refreshExpiresAt = now.AddDays(settings.RefreshTokenDays);
        var familyExpiresAt = now.AddDays(settings.FamilyMaxDays);
        var refreshToken = RefreshToken.Issue(
            user.Id,
            RefreshTokenCodec.Hash(rawRefreshToken),
            Guid.CreateVersion7(),
            now,
            refreshExpiresAt,
            familyExpiresAt);

        db.RefreshTokens.Add(refreshToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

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

        return new AuthResult(response, rawRefreshToken, refreshExpiresAt);
    }

    // A single UPDATE whose SET expressions read the row's current values: parallel wrong passwords queue on the row
    // lock and each one counts exactly once. Attempts that passed the early lockout check still verify their password,
    // but a correct one is rejected under the row lock in HandleAsync once any of them has locked the account.
    private async Task<bool> RegisterFailedLoginAsync(Guid userId, DateTimeOffset now, AuthOptions settings, CancellationToken cancellationToken)
    {
        var maxAttempts = settings.LockoutMaxAttempts;
        DateTimeOffset? lockUntil = now.AddMinutes(settings.LockoutMinutes);
        var lockAfterRestart = maxAttempts <= 1 ? lockUntil : null;

        await db.Users
            .Where(candidate => candidate.Id == userId)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(
                        candidate => candidate.FailedLoginCount,
                        candidate => candidate.LockoutEnd != null && candidate.LockoutEnd <= now
                            ? 1
                            : candidate.FailedLoginCount + 1)
                    .SetProperty(
                        candidate => candidate.LockoutEnd,
                        candidate => candidate.LockoutEnd != null && candidate.LockoutEnd <= now
                            ? lockAfterRestart
                            : (candidate.FailedLoginCount + 1 >= maxAttempts ? lockUntil : candidate.LockoutEnd)),
                cancellationToken);

        return await db.Users
            .AsNoTracking()
            .AnyAsync(candidate => candidate.Id == userId && candidate.LockoutEnd > now, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed login for user {UserId} ({Reason}) from {RemoteIp}")]
    private static partial void LogFailedLogin(ILogger logger, Guid? userId, string reason, string remoteIp);
}

internal sealed record LockedUserState(Guid SecurityStamp, DateTimeOffset? LockoutEnd);
