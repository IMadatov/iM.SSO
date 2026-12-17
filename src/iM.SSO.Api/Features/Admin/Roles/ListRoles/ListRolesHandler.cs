using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Roles.ListRoles;

public sealed class ListRolesHandler(AppDbContext db)
{
    public async Task<RoleResponse[]> HandleAsync(CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking()
            .Include(r => r.Permissions)
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);

        return roles.Select(RoleMappings.ToResponse).ToArray();
    }
}
