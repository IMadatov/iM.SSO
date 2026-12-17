using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Roles.UpdateRole;

public enum UpdateRoleStatus
{
    Ok,
    NotFound,
    DuplicateName,
}

public sealed record UpdateRoleOutcome(RoleResponse? Role, UpdateRoleStatus Status);

public sealed class UpdateRoleHandler(AppDbContext db)
{
    public async Task<UpdateRoleOutcome> HandleAsync(
        Guid id,
        RoleWriteRequest request,
        CancellationToken cancellationToken)
    {
        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (role is null)
        {
            return new UpdateRoleOutcome(null, UpdateRoleStatus.NotFound);
        }

        var permissions = request.Permissions ?? [];
        var name = request.Name.Trim();
        var normalized = name.ToUpperInvariant();
        if (await db.Roles.AnyAsync(r => r.NormalizedName == normalized && r.Id != id, cancellationToken))
        {
            return new UpdateRoleOutcome(null, UpdateRoleStatus.DuplicateName);
        }

        role.Name = name;
        role.NormalizedName = normalized;
        role.UpdatedAt = DateTimeOffset.UtcNow;

        db.RolePermissions.RemoveRange(role.Permissions);
        role.Permissions.Clear();
        foreach (var permission in permissions.Distinct(StringComparer.Ordinal))
        {
            role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = permission });
        }

        await db.SaveChangesAsync(cancellationToken);
        return new UpdateRoleOutcome(RoleMappings.ToResponse(role), UpdateRoleStatus.Ok);
    }
}
