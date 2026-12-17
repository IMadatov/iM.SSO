using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Shared.Auth;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Infrastructure.Identity;

public sealed class PermissionResolver(AppDbContext db) : IPermissionResolver
{
    public async Task<IReadOnlyList<string>> GetRoleNamesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await db.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Select(ur => ur.Role.Name)
            .OrderBy(n => n)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetEffectivePermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var rolePermissions = await db.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .SelectMany(ur => ur.Role.Permissions.Select(rp => rp.Permission))
            .ToListAsync(cancellationToken);

        var userPermissions = await db.UserPermissions
            .AsNoTracking()
            .Where(up => up.UserId == userId)
            .Select(up => up.Permission)
            .ToListAsync(cancellationToken);

        return Permissions.NormalizeEffective(rolePermissions.Concat(userPermissions));
    }
}
