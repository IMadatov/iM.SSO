using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins.ListAdmins;

public static class ListAdminsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", HandleAsync)
            .WithName("ListAdmins")
            .WithSummary("List all operators")
            .WithDescription(
                "Returns every non-archived operator with roleIds/roleNames. " +
                "Requires CanReadAdmins. Prefer PaginateAdmins for table UIs.")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<AdminResponse[]>();
    }

    private static async Task<IResult> HandleAsync(
        ListAdminsHandler handler,
        CancellationToken cancellationToken)
    {
        var admins = await handler.HandleAsync(cancellationToken);
        return Results.Ok(admins);
    }
}