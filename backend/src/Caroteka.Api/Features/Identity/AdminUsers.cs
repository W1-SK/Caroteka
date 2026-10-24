using System.Data;
using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain;
using Caroteka.Domain.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Identity;

public sealed record AdminUserDto
{
    public required Guid Id { get; init; }

    public required string UserName { get; init; }

    public required string Email { get; init; }

    public required IReadOnlyList<string> Roles { get; init; }

    public required bool IsLockedOut { get; init; }

    public DateTimeOffset? LockoutEnd { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}

public sealed class AdminUsersQuery : PageQuery
{
    public string? Search { get; set; }
}

public sealed class AdminUsersQueryValidator : AbstractValidator<AdminUsersQuery>
{
    private static readonly string[] AllowedSortFields = ["createdAt", "email", "userName"];

    public AdminUsersQueryValidator()
    {
        Include(new PageQueryValidator());

        RuleFor(query => query.Search)
            .MaximumLength(100)
            .When(query => query.Search is not null);

        RuleFor(query => query.SortBy)
            .Must(sortBy => AllowedSortFields.Contains(sortBy!, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"'sortBy' must be one of: {string.Join(", ", AllowedSortFields)}.")
            .When(query => !string.IsNullOrWhiteSpace(query.SortBy));
    }
}

public sealed partial class AdminUsers(ApplicationDbContext db, TimeProvider timeProvider, ILogger<AdminUsers> logger)
{
    public async Task<PagedResult<AdminUserDto>> ListAsync(AdminUsersQuery query, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var users = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = "%" + CompendiumReader.EscapeLike(query.Search.Trim().ToLowerInvariant()) + "%";
            users = users.Where(user =>
                EF.Functions.Like(user.NormalizedEmail, pattern, @"\")
                || EF.Functions.Like(user.NormalizedUserName, pattern, @"\"));
        }

        var desc = query.ResolvedSortOrder == SortOrder.Desc;
        var sorted = query.SortBy?.ToLowerInvariant() switch
        {
            "email" => (desc ? users.OrderByDescending(u => u.NormalizedEmail) : users.OrderBy(u => u.NormalizedEmail)).ThenBy(u => u.Id),
            "username" => (desc ? users.OrderByDescending(u => u.NormalizedUserName) : users.OrderBy(u => u.NormalizedUserName)).ThenBy(u => u.Id),
            _ => (desc ? users.OrderByDescending(u => u.CreatedAt) : users.OrderBy(u => u.CreatedAt)).ThenBy(u => u.Id),
        };

        var total = await sorted.CountAsync(cancellationToken);
        var rows = await sorted
            .Skip(query.Skip)
            .Take(query.ResolvedPageSize)
            .Select(user => new
            {
                user.Id,
                user.UserName,
                user.Email,
                Roles = user.Roles.Select(r => r.Role.ToString()).ToList(),
                user.LockoutEnd,
                user.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new AdminUserDto
            {
                Id = row.Id,
                UserName = row.UserName,
                Email = row.Email,
                Roles = [.. row.Roles.Order(StringComparer.Ordinal)],
                IsLockedOut = row.LockoutEnd is { } until && until > now,
                LockoutEnd = row.LockoutEnd,
                CreatedAt = row.CreatedAt,
            })
            .ToList();

        return PagedResult.Create(items, query, total);
    }

    public async Task<AdminUserDto> GrantRoleAsync(Guid callerUserId, Guid targetUserId, string roleName, CancellationToken cancellationToken)
    {
        if (!AppRoleNames.TryParse(roleName, out var role))
        {
            throw new DomainException($"Role '{roleName}' is not supported.");
        }

        var user = await db.Users
            .Include(candidate => candidate.Roles)
            .SingleOrDefaultAsync(candidate => candidate.Id == targetUserId, cancellationToken)
            ?? throw NotFoundException.For("User");

        var hadRole = user.Roles.Any(assignment => assignment.Role == role);
        user.GrantRole(role);

        if (!hadRole)
        {
            await db.SaveChangesAsync(cancellationToken);
            LogRoleGranted(logger, targetUserId, role, callerUserId);
        }

        return ToDto(user, timeProvider.GetUtcNow());
    }

    public async Task<AdminUserDto> RevokeRoleAsync(Guid callerUserId, Guid targetUserId, string roleName, CancellationToken cancellationToken)
    {
        if (!AppRoleNames.TryParse(roleName, out var role))
        {
            throw new DomainException($"Role '{roleName}' is not supported.");
        }

        if (role == AppRole.Player)
        {
            throw new DomainException("The Player role cannot be removed.");
        }

        if (callerUserId == targetUserId && role == AppRole.Admin)
        {
            throw new DomainException("You cannot remove your own Admin role.");
        }

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        if (role == AppRole.Admin)
        {
            // Lock all Admin role rows so concurrent revocations cannot drop the last Admin.
            var adminIds = await db.UserRoles
                .FromSqlRaw("SELECT user_id, role FROM user_roles WHERE role = 'Admin' FOR UPDATE")
                .Select(assignment => assignment.UserId)
                .ToListAsync(cancellationToken);

            if (adminIds.Contains(targetUserId) && adminIds.Count <= 1)
            {
                throw new DomainException("Cannot remove the last Admin.");
            }
        }

        var user = await db.Users
            .Include(candidate => candidate.Roles)
            .SingleOrDefaultAsync(candidate => candidate.Id == targetUserId, cancellationToken)
            ?? throw NotFoundException.For("User");

        var hadRole = user.Roles.Any(assignment => assignment.Role == role);
        user.RevokeRole(role);

        if (hadRole)
        {
            await db.SaveChangesAsync(cancellationToken);

            if (role is AppRole.Admin or AppRole.DungeonMaster)
            {
                await db.RefreshTokens
                    .Where(token => token.UserId == targetUserId && token.RevokedAt == null)
                    .ExecuteUpdateAsync(
                        set => set
                            .SetProperty(token => token.RevokedAt, now)
                            .SetProperty(token => token.RevokedReason, "RoleRevoked"),
                        cancellationToken);
            }

            LogRoleRevoked(logger, targetUserId, role, callerUserId);
        }

        await transaction.CommitAsync(cancellationToken);
        return ToDto(user, now);
    }

    private static AdminUserDto ToDto(User user, DateTimeOffset now) => new()
    {
        Id = user.Id,
        UserName = user.UserName,
        Email = user.Email,
        Roles = [.. user.Roles.Select(assignment => assignment.Role.ToString()).Order(StringComparer.Ordinal)],
        IsLockedOut = user.IsLockedOut(now),
        LockoutEnd = user.LockoutEnd,
        CreatedAt = user.CreatedAt,
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Granted role {Role} to user {TargetUserId} by admin {AdminUserId}")]
    private static partial void LogRoleGranted(ILogger logger, Guid targetUserId, AppRole role, Guid adminUserId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Revoked role {Role} from user {TargetUserId} by admin {AdminUserId}")]
    private static partial void LogRoleRevoked(ILogger logger, Guid targetUserId, AppRole role, Guid adminUserId);
}
