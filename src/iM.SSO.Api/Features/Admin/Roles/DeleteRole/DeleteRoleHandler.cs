using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Roles.DeleteRole;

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
