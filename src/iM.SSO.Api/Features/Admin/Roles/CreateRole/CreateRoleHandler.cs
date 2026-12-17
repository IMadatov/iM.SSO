using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Roles.CreateRole;

public sealed record CreateRoleOutcome(RoleResponse? Created, bool DuplicateName);

public sealed class CreateRoleHandler(AppDbContext db)
{
    public async Task<CreateRoleOutcome> HandleAsync(RoleWriteRequest request, CancellationToken cancellationToken)
    {
        var permissions = request.Permissions ?? [];
        var name = request.Name.Trim();
        var normalized = name.ToUpperInvariant();
        if (await db.Roles.AnyAsync(r => r.NormalizedName == normalized, cancellationToken))
        {
            return new CreateRoleOutcome(null, true);
        }

        var now = DateTimeOffset.UtcNow;
        var role = new Role
        {
            Id = Guid.NewGuid(),
            Name = name,
            NormalizedName = normalized,
            CreatedAt = now,
            UpdatedAt = now,
        };
        foreach (var permission in permissions.Distinct(StringComparer.Ordinal))
        {
            role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = permission });
        }

        db.Roles.Add(role);
        await db.SaveChangesAsync(cancellationToken);
        return new CreateRoleOutcome(RoleMappings.ToResponse(role), false);
    }
}
