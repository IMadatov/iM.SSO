using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSessions.ListAdminSessions;

public sealed class ListAdminSessionsHandler(AppDbContext db)
{
    public async Task<SessionResponse[]?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == id, cancellationToken))
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var tokens = await db.OperatorRefreshTokens.AsNoTracking()
            .Where(t => t.UserId == id && t.RevokedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

        return tokens
            .GroupBy(t => t.SessionId)
            .Select(g =>
            {
                var latest = g.OrderByDescending(t => t.CreatedAt).First();
                return new SessionResponse(
                    latest.SessionId.ToString(),
                    latest.SessionId.ToString(),
                    DeviceName: null,
                    Platform: null,
                    Os: null,
                    AppVersion: null,
                    Ip: null,
                    UserAgent: null,
                    latest.CreatedAt,
                    LastUsedAt: latest.UpdatedAt,
                    latest.ExpiresAt,
                    IsCurrent: false);
            })
            .ToArray();
    }
}
