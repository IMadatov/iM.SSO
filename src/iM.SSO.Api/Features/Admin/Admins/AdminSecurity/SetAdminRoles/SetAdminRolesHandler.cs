using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminRoles;

public enum SetAdminRolesStatus
{
    Ok,
    NotFound,
    MissingRoles,
}

public sealed record SetAdminRolesOutcome(AdminResponse? Admin, SetAdminRolesStatus Status);

public sealed class SetAdminRolesHandler(AppDbContext db)
{
    public async Task<SetAdminRolesOutcome> HandleAsync(
        Guid id,
        SetRolesRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return new SetAdminRolesOutcome(null, SetAdminRolesStatus.NotFound);
        }

        var roleIds = AdminMappings.ParseRoleIds(request.RoleIds);
        if (!await AdminMappings.RolesExistAsync(db, roleIds, cancellationToken))
        {
            return new SetAdminRolesOutcome(null, SetAdminRolesStatus.MissingRoles);
        }

        db.UserRoles.RemoveRange(user.UserRoles);
        foreach (var roleId in roleIds)
        {
            db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roleId });
        }

        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var updated = await AdminMappings.LoadUsersQuery(db, archive: false)
            .FirstAsync(u => u.Id == id, cancellationToken);
        return new SetAdminRolesOutcome(AdminMappings.ToResponse(updated), SetAdminRolesStatus.Ok);
    }
}