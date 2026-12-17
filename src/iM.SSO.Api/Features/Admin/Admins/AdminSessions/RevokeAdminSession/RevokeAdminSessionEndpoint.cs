using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSessions.RevokeAdminSession;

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
