using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Caroteka.Api.Infrastructure.Configuration;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Domain.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Caroteka.Api.Features.Identity;

public sealed class JwtTokenService(
    IOptions<JwtOptions> jwtOptions,
    IOptions<AuthOptions> authOptions,
    TimeProvider timeProvider)
{
    private readonly JwtSecurityTokenHandler _handler = new() { MapInboundClaims = false };

    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(User user, IReadOnlyCollection<string> roles)
    {
        var jwt = jwtOptions.Value;
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(authOptions.Value.AccessTokenMinutes);

        var claims = new List<Claim>(5 + roles.Count)
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString("D")),
            new(JwtRegisteredClaimNames.UniqueName, user.UserName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("D")),
            new(JwtRegisteredClaimNames.Iat, EpochTime.GetIntDate(now.UtcDateTime).ToString(System.Globalization.CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
            new(AppClaimTypes.SecurityStamp, user.SecurityStamp.ToString("D")),
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(AppClaimTypes.Role, role));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: jwt.Issuer,
            audience: jwt.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        return (_handler.WriteToken(token), expiresAt);
    }
}
