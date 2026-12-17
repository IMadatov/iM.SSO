using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class RepairAdminHandler(AppDbContext db)
{
    public async Task<AdminResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await db.Users.IgnoreQueryFilters()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == id && u.IsDeleted, cancellationToken);
        if (user is null)
        {
            return null;
        }

        user.IsDeleted = false;
        user.DeletedAt = null;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return AdminMappings.ToResponse(user);
    }
}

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
