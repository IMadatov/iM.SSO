using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSessions.RevokeAdminSessions;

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
