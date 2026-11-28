using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Caroteka.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Infrastructure.Security;

// Access tokens are stateless, so a revoked role or a changed password would otherwise stay usable until the
// token expires. Every authenticated request re-reads the stamp and the roles from the database instead.
internal static class SecurityStampValidator
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        if (context.Principal?.Identity is not ClaimsIdentity identity
            || !Guid.TryParse(identity.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            || !Guid.TryParse(identity.FindFirst(AppClaimTypes.SecurityStamp)?.Value, out var stamp))
        {
            context.Fail("The access token is missing a valid subject or security stamp.");
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
        var current = await db.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new
            {
                user.SecurityStamp,
                Roles = user.Roles.Select(assignment => assignment.Role).ToList(),
            })
            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

        if (current is null || current.SecurityStamp != stamp)
        {
            context.Fail("The access token is no longer valid.");
            return;
        }

        foreach (var roleClaim in identity.FindAll(AppClaimTypes.Role).ToList())
        {
            identity.RemoveClaim(roleClaim);
        }

        foreach (var role in current.Roles)
        {
            identity.AddClaim(new Claim(AppClaimTypes.Role, role.ToString()));
        }
    }
}
