using System.ComponentModel;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Caroteka.Api.Features.Identity;

public sealed record RegisterRequest(
    string Email,
    string UserName,
    string Password,
    string PasswordConfirmation,
    [property: Description("Absolute https:// URL or a path starting with a single /. Other schemes are rejected with 422.")]
    string? AvatarUrl = null);

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(User.EmailMaxLength);

        RuleFor(request => request.UserName)
            .NotEmpty()
            .Length(User.UserNameMinLength, User.UserNameMaxLength)
            .Matches("^[a-zA-Z0-9_.-]+$")
            .WithMessage("Username may contain only letters, digits, '.', '_' and '-'.");

        RuleFor(request => request.Password)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128);

        RuleFor(request => request.PasswordConfirmation)
            .NotEmpty()
            .Equal(request => request.Password)
            .WithMessage("Passwords do not match.");

        RuleFor(request => request.AvatarUrl)
            .MaximumLength(User.AvatarUrlMaxLength)
            .Must(avatarUrl => AvatarUrlPolicy.IsAllowed(avatarUrl!.Trim()))
            .WithMessage("Avatar URL must be an https:// URL or a path starting with a single '/'.")
            .When(request => !string.IsNullOrWhiteSpace(request.AvatarUrl));
    }
}

public sealed partial class Register(
    ApplicationDbContext db,
    PasswordHasher passwordHasher,
    JwtTokenService jwtTokenService,
    IOptions<AuthOptions> authOptions,
    TimeProvider timeProvider,
    ILogger<Register> logger)
{
    public async Task<AuthResult> HandleAsync(RegisterRequest request, string? remoteIp, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var normalizedUserName = request.UserName.Trim().ToLowerInvariant();

        var exists = await db.Users.AnyAsync(
            user => user.NormalizedEmail == normalizedEmail || user.NormalizedUserName == normalizedUserName,
            cancellationToken);

        if (exists)
        {
            throw new ConflictException("An account with this email or username already exists.");
        }

        var now = timeProvider.GetUtcNow();
        var passwordHash = await passwordHasher.HashAsync(request.Password, cancellationToken);
        var user = User.Create(request.Email, request.UserName, passwordHash, now, request.AvatarUrl);

        var rawRefreshToken = RefreshTokenCodec.Generate();
        var settings = authOptions.Value;
        var refreshExpiresAt = now.AddDays(settings.RefreshTokenDays);
        var familyExpiresAt = now.AddDays(settings.FamilyMaxDays);
        var refreshToken = RefreshToken.Issue(
            user.Id,
            RefreshTokenCodec.Hash(rawRefreshToken),
            Guid.CreateVersion7(),
            now,
            refreshExpiresAt,
            familyExpiresAt);

        db.Users.Add(user);
        db.RefreshTokens.Add(refreshToken);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("An account with this email or username already exists.");
        }

        LogRegistered(logger, user.Id, remoteIp ?? "unknown");

        IReadOnlyList<string> roles = [AppRoleNames.Player];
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Registered user {UserId} from {RemoteIp}")]
    private static partial void LogRegistered(ILogger logger, Guid userId, string remoteIp);
}
