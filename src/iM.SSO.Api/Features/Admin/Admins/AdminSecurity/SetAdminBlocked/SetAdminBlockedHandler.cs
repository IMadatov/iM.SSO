using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminBlocked;

public sealed class SetAdminBlockedHandler(AppDbContext db, IOperatorTokenService tokens)
{
    public async Task<AdminResponse?> HandleAsync(
        Guid id,
        SetBlockedRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        user.IsActive = !request.IsBlocked;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        if (request.IsBlocked)
        {
            await tokens.RevokeAllSessionsForUserAsync(id, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return AdminMappings.ToResponse(user);
    }
}