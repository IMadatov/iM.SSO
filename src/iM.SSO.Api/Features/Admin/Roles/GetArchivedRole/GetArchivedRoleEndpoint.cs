using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Roles.GetArchivedRole;

public static class GetArchivedRoleEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/archive/{id:guid}", HandleAsync)
            .WithName("GetArchivedRole")
            .WithSummary("Get archived role by id")
            .WithDescription("Returns one soft-deleted role. 404 if not found in archive.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        GetArchivedRoleHandler handler,
        CancellationToken cancellationToken)
    {
        var role = await handler.HandleAsync(id, cancellationToken);
        return role is null ? Results.NotFound() : Results.Ok(role);
    }
}
