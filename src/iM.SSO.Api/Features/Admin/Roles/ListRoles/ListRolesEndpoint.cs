using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Roles.ListRoles;

public static class ListRolesEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", HandleAsync)
            .WithName("ListRoles")
            .WithSummary("List all roles")
            .WithDescription(
                "Returns every non-archived role with assigned permission keys. " +
                "Requires CanReadRoles. Prefer PaginateRoles for table UIs.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<RoleResponse[]>();
    }

    private static async Task<IResult> HandleAsync(
        ListRolesHandler handler,
        CancellationToken cancellationToken)
    {
        var roles = await handler.HandleAsync(cancellationToken);
        return Results.Ok(roles);
    }
}
