using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins.DeleteAdmin;

public static class DeleteAdminEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}", HandleAsync)
            .WithName("DeleteAdmin")
            .WithSummary("Archive (soft-delete) operator")
            .WithDescription(
                "Soft-deletes the operator and typically revokes sessions. Use RepairAdmin to restore.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        DeleteAdminHandler handler,
        CancellationToken cancellationToken)
    {
        var admin = await handler.HandleAsync(id, cancellationToken);
        return admin is null ? Results.NotFound() : Results.Ok(admin);
    }
}