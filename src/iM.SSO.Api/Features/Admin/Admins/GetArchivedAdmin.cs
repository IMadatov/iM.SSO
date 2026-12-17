using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class GetArchivedAdminHandler(AppDbContext db)
{
    public async Task<AdminResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await AdminMappings.LoadUsersQuery(db, archive: true)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null ? null : AdminMappings.ToResponse(user);
    }
}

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
