using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins;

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

public static class ListAdminSessionsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/sessions", HandleAsync)
            .WithName("ListAdminSessions")
            .WithSummary("List operator refresh sessions")
            .WithDescription("Lists active/known refresh sessions for the operator (device, created, last used).")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<SessionResponse[]>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        ListAdminSessionsHandler handler,
        CancellationToken cancellationToken)
    {
        var sessions = await handler.HandleAsync(id, cancellationToken);
        return sessions is null ? Results.NotFound() : Results.Ok(sessions);
    }
}
