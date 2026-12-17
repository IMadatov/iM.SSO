using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Roles.GetArchivedRole;

public sealed class GetArchivedRoleHandler(AppDbContext db)
{
    public async Task<RoleResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await db.Roles.IgnoreQueryFilters().AsNoTracking()
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Id == id && r.IsDeleted, cancellationToken);
        return role is null ? null : RoleMappings.ToResponse(role);
    }
}
