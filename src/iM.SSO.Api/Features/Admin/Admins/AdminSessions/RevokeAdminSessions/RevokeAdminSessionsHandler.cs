using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSessions.RevokeAdminSessions;

public sealed class RevokeAdminSessionsHandler(AppDbContext db)
{
    public async Task<RevokedCountResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == id, cancellationToken))
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var active = await db.OperatorRefreshTokens
            .Where(t => t.UserId == id && t.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in active)
        {
            token.RevokedAt = now;
            token.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new RevokedCountResponse(active.Count);
    }
}
