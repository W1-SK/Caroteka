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
            user.RegisterFailedLogin(now, settings.LockoutMaxAttempts, TimeSpan.FromMinutes(settings.LockoutMinutes));
            await db.SaveChangesAsync(cancellationToken);
            LogFailedLogin(logger, user.Id, user.IsLockedOut(now) ? "LockedOutTriggered" : "BadPassword", clientIp);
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
        var lockedStamp = await db.Database
            .SqlQuery<Guid>($"SELECT security_stamp AS \"Value\" FROM users WHERE id = {user.Id} FOR NO KEY UPDATE")
            .ToListAsync(cancellationToken);

        if (lockedStamp.Count == 0 || lockedStamp[0] != user.SecurityStamp)
        {
            LogFailedLogin(logger, user.Id, "CredentialsChanged", clientIp);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        // An unchanged stamp means an unchanged password, so the rehash cannot overwrite a concurrent change.
        if (upgradedHash is not null)
        {
            user.UpgradePasswordHash(upgradedHash);
        }

        user.ResetLockout();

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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed login for user {UserId} ({Reason}) from {RemoteIp}")]
    private static partial void LogFailedLogin(ILogger logger, Guid? userId, string reason, string remoteIp);
}
