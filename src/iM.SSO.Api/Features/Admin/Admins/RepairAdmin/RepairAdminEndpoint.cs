using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins.RepairAdmin;

public static class RepairAdminEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/repair/{id:guid}", HandleAsync)
            .WithName("RepairAdmin")
            .WithSummary("Restore archived operator")
            .WithDescription("Clears soft-delete on an archived operator and returns the restored AdminResponse.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        RepairAdminHandler handler,
        CancellationToken cancellationToken)
    {
        var admin = await handler.HandleAsync(id, cancellationToken);
        return admin is null ? Results.NotFound() : Results.Ok(admin);
    }
}