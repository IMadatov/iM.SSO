using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.RepairAdmin;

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