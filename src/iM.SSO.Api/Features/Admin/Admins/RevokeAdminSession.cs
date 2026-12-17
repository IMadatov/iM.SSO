using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins;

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

public static class RevokeAdminSessionEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}/sessions/{sessionId:guid}", HandleAsync)
            .WithName("RevokeAdminSession")
            .WithSummary("Revoke one operator session")
            .WithDescription("Revokes a single refresh session by sessionId. 404 if operator or session missing.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<SuccessResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        Guid sessionId,
        RevokeAdminSessionHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(id, sessionId, cancellationToken);
        return response is null ? Results.NotFound() : Results.Ok(response);
    }
}
