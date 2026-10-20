using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Identity;

public sealed class GetCurrentUserProfile(ApplicationDbContext db)
{
    public async Task<UserProfileDto> HandleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .AsNoTracking()
            .Where(candidate => candidate.Id == userId)
            .Select(candidate => new
            {
                candidate.Id,
                candidate.UserName,
                candidate.Email,
                candidate.AvatarUrl,
                Roles = candidate.Roles.Select(role => role.Role.ToString()).ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new UnauthorizedException("User account no longer exists.");

        return new UserProfileDto
        {
            Id = user.Id,
            UserName = user.UserName,
            Email = user.Email,
            AvatarUrl = user.AvatarUrl,
            Roles = [.. user.Roles.Order(StringComparer.Ordinal)],
        };
    }
}
