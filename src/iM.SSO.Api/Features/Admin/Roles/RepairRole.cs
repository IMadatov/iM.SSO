using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Roles;

public sealed class RepairRoleHandler(AppDbContext db)
{
    public async Task<RoleResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await db.Roles.IgnoreQueryFilters()
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Id == id && r.IsDeleted, cancellationToken);
        if (role is null)
        {
            return null;
        }

        role.IsDeleted = false;
        role.DeletedAt = null;
        role.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return RoleMappings.ToResponse(role);
    }
}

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
