using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Roles;

public sealed class GetRoleHandler(AppDbContext db)
{
    public async Task<RoleResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await db.Roles.AsNoTracking()
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        return role is null ? null : RoleMappings.ToResponse(role);
    }
}

public static class GetRoleEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}", HandleAsync)
            .WithName("GetRole")
            .WithSummary("Get role by id")
            .WithDescription("Returns one active role including permission keys. 404 if missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        GetRoleHandler handler,
        CancellationToken cancellationToken)
    {
        var role = await handler.HandleAsync(id, cancellationToken);
        return role is null ? Results.NotFound() : Results.Ok(role);
    }
}
