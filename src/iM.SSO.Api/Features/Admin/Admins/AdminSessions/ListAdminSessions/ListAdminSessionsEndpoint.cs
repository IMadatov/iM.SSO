using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSessions.ListAdminSessions;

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
