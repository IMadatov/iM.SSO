using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins.GetArchivedAdmin;

public static class GetArchivedAdminEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/archive/{id:guid}", HandleAsync)
            .WithName("GetArchivedAdmin")
            .WithSummary("Get archived operator by id")
            .WithDescription("Returns one soft-deleted operator. 404 if not found in archive.")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        GetArchivedAdminHandler handler,
        CancellationToken cancellationToken)
    {
        var admin = await handler.HandleAsync(id, cancellationToken);
        return admin is null ? Results.NotFound() : Results.Ok(admin);
    }
}