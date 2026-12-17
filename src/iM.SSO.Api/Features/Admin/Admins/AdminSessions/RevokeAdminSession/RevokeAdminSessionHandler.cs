using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSessions.RevokeAdminSession;

public sealed class RevokeAdminSessionHandler(AppDbContext db)
{
    public async Task<SuccessResponse?> HandleAsync(Guid id, Guid sessionId, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == id, cancellationToken))
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var tokens = await db.OperatorRefreshTokens
            .Where(t => t.UserId == id && t.SessionId == sessionId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);
        if (tokens.Count == 0)
        {
            return null;
        }

        foreach (var token in tokens)
        {
            token.RevokedAt = now;
            token.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new SuccessResponse(true);
    }
}
