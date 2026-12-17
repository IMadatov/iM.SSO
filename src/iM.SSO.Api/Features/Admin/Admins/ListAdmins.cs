using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class ListAdminsHandler(AppDbContext db)
{
    public async Task<AdminResponse[]> HandleAsync(CancellationToken cancellationToken)
    {
        var users = await AdminMappings.LoadUsersQuery(db, archive: false)
            .OrderBy(u => u.Email)
            .ToListAsync(cancellationToken);
        return users.Select(AdminMappings.ToResponse).ToArray();
    }
}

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
