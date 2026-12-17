using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Roles.DeleteRole;

public static class DeleteRoleEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}", HandleAsync)
            .WithName("DeleteRole")
            .WithSummary("Archive (soft-delete) role")
            .WithDescription(
                "Soft-deletes the role. Operators keep UserRole links until reassigned; " +
                "effective permissions drop for archived roles. Use RepairRole to restore.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        DeleteRoleHandler handler,
        CancellationToken cancellationToken)
    {
        var role = await handler.HandleAsync(id, cancellationToken);
        return role is null ? Results.NotFound() : Results.Ok(role);
    }
}
