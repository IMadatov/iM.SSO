using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins;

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

public static class RevokeAdminSessionsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}/sessions", HandleAsync)
            .WithName("RevokeAdminSessions")
            .WithSummary("Revoke all operator sessions")
            .WithDescription("Revokes every refresh session for the operator. Returns revoked count.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<RevokedCountResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        RevokeAdminSessionsHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(id, cancellationToken);
        return response is null ? Results.NotFound() : Results.Ok(response);
    }
}
