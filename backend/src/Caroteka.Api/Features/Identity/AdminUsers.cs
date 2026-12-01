using System.Data;
using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain;
using Caroteka.Domain.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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

        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken))
        {
            await EnsureCallerIsAdminAsync(callerUserId, cancellationToken);

            var user = await LoadUserAsync(targetUserId, cancellationToken);
            var hadRole = user.Roles.Any(assignment => assignment.Role == role);
            user.GrantRole(role);

            if (hadRole)
            {
                await transaction.CommitAsync(cancellationToken);
                return ToDto(user, timeProvider.GetUtcNow());
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                LogRoleGranted(logger, targetUserId, role, callerUserId);
                return ToDto(user, timeProvider.GetUtcNow());
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // A parallel grant of the same role committed first; the outcome the caller asked for already holds.
                await transaction.RollbackAsync(cancellationToken);
            }
        }

        db.ChangeTracker.Clear();
        var current = await db.Users
            .AsNoTracking()
            .Include(candidate => candidate.Roles)
            .SingleOrDefaultAsync(candidate => candidate.Id == targetUserId, cancellationToken)
            ?? throw NotFoundException.For("User");

        return ToDto(current, timeProvider.GetUtcNow());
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
            // Lock all Admin rows, including the caller's, in one ordered statement instead of taking a share lock on
            // the caller's row first: two admins revoking each other then serialize here rather than deadlocking,
            // and the loser sees that the caller no longer holds Admin.
            var adminIds = await db.UserRoles
                .FromSql($"SELECT user_id, role FROM user_roles WHERE role = 'Admin' ORDER BY user_id FOR UPDATE")
                .Select(assignment => assignment.UserId)
                .ToListAsync(cancellationToken);

            if (!adminIds.Contains(callerUserId))
            {
                throw CallerNotAdmin();
            }

            // Defense in depth: the caller is an Admin and cannot target themselves, so with the rows locked this only
            // fires if the role data was changed outside this code path.
            if (adminIds.Contains(targetUserId) && adminIds.Count <= 1)
            {
                throw new DomainException("Cannot remove the last Admin.");
            }
        }
        else
        {
            await EnsureCallerIsAdminAsync(callerUserId, cancellationToken);
        }

        var user = await LoadUserAsync(targetUserId, cancellationToken);

        var hadRole = user.Roles.Any(assignment => assignment.Role == role);
        user.RevokeRole(role);

        if (hadRole)
        {
            // Users row (stamp) before the token revoke: Login/Refresh lock that row, so a racing session is rejected or revoked.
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

    // The caller's token was validated against the database at authentication time, but a revocation may commit
    // between that check and this transaction; the share lock keeps the caller's Admin row until we commit.
    private async Task EnsureCallerIsAdminAsync(Guid callerUserId, CancellationToken cancellationToken)
    {
        var isAdmin = await db.UserRoles
            .FromSql($"SELECT user_id, role FROM user_roles WHERE user_id = {callerUserId} AND role = 'Admin' FOR SHARE")
            .Select(assignment => assignment.UserId)
            .ToListAsync(cancellationToken);

        if (isAdmin.Count == 0)
        {
            throw CallerNotAdmin();
        }
    }

    private async Task<User> LoadUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Users
            .Include(candidate => candidate.Roles)
            .SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
        ?? throw NotFoundException.For("User");

    private static ForbiddenException CallerNotAdmin() => new("Only an Admin can change user roles.");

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
