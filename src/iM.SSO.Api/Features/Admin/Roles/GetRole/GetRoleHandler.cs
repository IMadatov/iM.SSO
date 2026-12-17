using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Roles.GetRole;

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
