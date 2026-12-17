using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins.GetAdmin;

public static class GetAdminEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}", HandleAsync)
            .WithName("GetAdmin")
            .WithSummary("Get operator by id")
            .WithDescription("Returns one active operator including roleIds and roleNames. 404 if missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        GetAdminHandler handler,
        CancellationToken cancellationToken)
    {
        var admin = await handler.HandleAsync(id, cancellationToken);
        return admin is null ? Results.NotFound() : Results.Ok(admin);
    }
}