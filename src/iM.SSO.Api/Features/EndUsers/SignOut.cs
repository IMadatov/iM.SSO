using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserSignOutResponse(bool Success);

public sealed class EndUserSignOutHandler(AppDbContext db)
{
    public async Task HandleAsync(string? sessionToken, CancellationToken cancellationToken)
    {
        if (sessionToken is null)
        {
            return;
        }

        var tokenHash = TokenHasher.Hash(sessionToken);
        var session = await db.EndUserSessions
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash, cancellationToken);
        if (session is null || session.RevokedAt is not null)
        {
            return;
        }

        session.RevokedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }
}

public static class EndUserSignOutEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-out", HandleAsync)
            .WithName("SignOutEndUser")
            .WithSummary("End-user sign-out")
            .WithDescription(
                "Revokes the SSO session behind the imsso_session cookie and deletes the cookie. Anonymous and " +
                "idempotent: always 200, even with no cookie or an unknown, expired, or revoked session. " +
                "After sign-out, /generate returns 401 until the end-user signs in again.")
            .AllowAnonymous()
            .Produces<EndUserSignOutResponse>();
    }

    private static async Task<IResult> HandleAsync(
        EndUserSignOutHandler handler,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(EndUserSessionCookie.Read(httpContext.Request), cancellationToken);
        EndUserSessionCookie.Delete(httpContext.Response);
        return Results.Ok(new EndUserSignOutResponse(true));
    }
}
