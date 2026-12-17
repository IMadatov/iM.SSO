using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class DeleteAdminHandler(AppDbContext db, IOperatorTokenService tokens)
{
    public async Task<AdminResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        user.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
        user.IsActive = false;
        await tokens.RevokeAllSessionsForUserAsync(id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var deleted = await AdminMappings.LoadUsersQuery(db, archive: true)
            .FirstAsync(u => u.Id == id, cancellationToken);
        return AdminMappings.ToResponse(deleted);
    }
}

public static class DeleteAdminEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}", HandleAsync)
            .WithName("DeleteAdmin")
            .WithSummary("Archive (soft-delete) operator")
            .WithDescription(
                "Soft-deletes the operator and typically revokes sessions. Use RepairAdmin to restore.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        DeleteAdminHandler handler,
        CancellationToken cancellationToken)
    {
        var admin = await handler.HandleAsync(id, cancellationToken);
        return admin is null ? Results.NotFound() : Results.Ok(admin);
    }
}
