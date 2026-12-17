using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Roles.RepairRole;

public static class RepairRoleEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/repair/{id:guid}", HandleAsync)
            .WithName("RepairRole")
            .WithSummary("Restore archived role")
            .WithDescription("Clears soft-delete on an archived role and returns the restored RoleResponse.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        RepairRoleHandler handler,
        CancellationToken cancellationToken)
    {
        var role = await handler.HandleAsync(id, cancellationToken);
        return role is null ? Results.NotFound() : Results.Ok(role);
    }
}
