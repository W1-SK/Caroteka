using Caroteka.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Identity;

public sealed class Logout(ApplicationDbContext db, TimeProvider timeProvider)
{
    public async Task HandleAsync(Guid userId, string? rawToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return;
        }

        var tokenHash = RefreshTokenCodec.Hash(rawToken);
        var now = timeProvider.GetUtcNow();

        await db.RefreshTokens
            .Where(token => token.TokenHash == tokenHash && token.UserId == userId && token.RevokedAt == null)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(token => token.RevokedAt, now)
                    .SetProperty(token => token.RevokedReason, "Logout"),
                cancellationToken);
    }
}
