using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.EndUsers;

public static class EndUserSessionLookup
{
    public static async Task<EndUser?> FindSignedInUserAsync(
        AppDbContext db,
        string? sessionToken,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (sessionToken is null)
        {
            return null;
        }

        var tokenHash = TokenHasher.Hash(sessionToken);
        var session = await db.EndUserSessions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash, cancellationToken);
        if (session is null || !session.IsActive(now))
        {
            return null;
        }

        var user = await db.EndUsers.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == session.EndUserId, cancellationToken);
        return user is { IsActive: true } ? user : null;
    }
}
