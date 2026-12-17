using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Roles.RepairRole;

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
