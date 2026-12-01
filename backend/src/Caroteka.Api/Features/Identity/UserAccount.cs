using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain;
using Caroteka.Domain.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Caroteka.Api.Features.Identity;

public sealed record UpdateProfileRequest(string UserName);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record ChangeEmailRequest(string NewEmail, string CurrentPassword);

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator() =>
        RuleFor(request => request.UserName)
            .NotEmpty()
            .Length(User.UserNameMinLength, User.UserNameMaxLength)
            .Matches("^[a-zA-Z0-9_.-]+$")
            .WithMessage("Username may contain only letters, digits, '.', '_' and '-'.");
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(request => request.CurrentPassword)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(request => request.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128);
    }
}

public sealed class ChangeEmailRequestValidator : AbstractValidator<ChangeEmailRequest>
{
    public ChangeEmailRequestValidator()
    {
        RuleFor(request => request.NewEmail)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(User.EmailMaxLength);

        RuleFor(request => request.CurrentPassword)
            .NotEmpty()
            .MaximumLength(128);
    }
}

public sealed class UpdateProfile(ApplicationDbContext db)
{
    public async Task<UserProfileDto> HandleAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .Include(candidate => candidate.Roles)
            .SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException("User account no longer exists.");

        var normalizedUserName = request.UserName.Trim().ToLowerInvariant();
        if (!string.Equals(user.NormalizedUserName, normalizedUserName, StringComparison.Ordinal))
        {
            var taken = await db.Users.AnyAsync(
                candidate => candidate.NormalizedUserName == normalizedUserName && candidate.Id != userId,
                cancellationToken);
            if (taken)
            {
                throw new ConflictException("This username is already taken.");
            }
        }

        user.UpdateProfile(request.UserName);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("This username is already taken.");
        }

        return ToDto(user);
    }

    internal static UserProfileDto ToDto(User user) => new()
    {
        Id = user.Id,
        UserName = user.UserName,
        Email = user.Email,
        AvatarUrl = user.AvatarUrl,
        Roles = [.. user.Roles.Select(role => role.Role.ToString()).Order(StringComparer.Ordinal)],
    };
}

public sealed class ChangePassword(ApplicationDbContext db, PasswordHasher passwordHasher, TimeProvider timeProvider)
{
    public async Task HandleAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException("User account no longer exists.");

        if (!await passwordHasher.VerifyAsync(request.CurrentPassword, user.PasswordHash, cancellationToken))
        {
            // 422, not 401: a 401 here would make clients refresh the session and retry instead of showing the error.
            throw new DomainException("Current password is incorrect.");
        }

        if (await passwordHasher.VerifyAsync(request.NewPassword, user.PasswordHash, cancellationToken))
        {
            throw new DomainException("New password must differ from the current password.");
        }

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Users row (stamp) before the token revoke: Login/Refresh lock that row, so a racing session is rejected or revoked.
        user.ChangePassword(await passwordHasher.HashAsync(request.NewPassword, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);

        await db.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(token => token.RevokedAt, now)
                    .SetProperty(token => token.RevokedReason, "PasswordChanged"),
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }
}

public sealed class ChangeEmail(ApplicationDbContext db, PasswordHasher passwordHasher, TimeProvider timeProvider)
{
    public async Task<UserProfileDto> HandleAsync(Guid userId, ChangeEmailRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .Include(candidate => candidate.Roles)
            .SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException("User account no longer exists.");

        if (!await passwordHasher.VerifyAsync(request.CurrentPassword, user.PasswordHash, cancellationToken))
        {
            // 422, not 401: a 401 here would make clients refresh the session and retry instead of showing the error.
            throw new DomainException("Current password is incorrect.");
        }

        user.ChangeEmail(request.NewEmail);

        var taken = await db.Users.AnyAsync(
            candidate => candidate.NormalizedEmail == user.NormalizedEmail && candidate.Id != userId,
            cancellationToken);
        if (taken)
        {
            throw new ConflictException("An account with this email already exists.");
        }

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Users row (stamp) before the token revoke: Login/Refresh lock that row, so a racing session is rejected or revoked.
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("An account with this email already exists.");
        }

        await db.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(token => token.RevokedAt, now)
                    .SetProperty(token => token.RevokedReason, "EmailChanged"),
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return UpdateProfile.ToDto(user);
    }
}
