using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Roles;

public sealed class DeleteRoleHandler(AppDbContext db)
{
    public async Task<RoleResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (role is null)
        {
            return null;
        }

        role.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
        await db.SaveChangesAsync(cancellationToken);
        return RoleMappings.ToResponse(role);
    }
}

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
