using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class GetAdminHandler(AppDbContext db)
{
    public async Task<AdminResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await AdminMappings.LoadUsersQuery(db, archive: false)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null ? null : AdminMappings.ToResponse(user);
    }
}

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
