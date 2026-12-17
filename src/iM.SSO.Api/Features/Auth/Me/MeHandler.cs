using iM.SSO.Infrastructure.Identity;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Auth.Me;

public sealed class MeHandler(AppDbContext db, IPermissionResolver permissionResolver)
{
    public async Task<MeResponse?> HandleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return null;
        }

        var permissions = await permissionResolver.GetEffectivePermissionsAsync(user.Id, cancellationToken);
        return new MeResponse(user.Id.ToString(), user.Email, user.DisplayName, permissions);
    }
}
