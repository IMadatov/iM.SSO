using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.DeleteAdmin;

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