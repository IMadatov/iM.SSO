using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.UpdateAdmin;

public enum UpdateAdminStatus
{
    Ok,
    NotFound,
    EmailRequired,
    InvalidName,
    MissingRoles,
    DuplicateEmail,
}

public sealed record UpdateAdminOutcome(AdminResponse? Admin, UpdateAdminStatus Status, string? Error);

public sealed class UpdateAdminHandler(AppDbContext db)
{
    public async Task<UpdateAdminOutcome> HandleAsync(
        Guid id,
        AdminUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return new UpdateAdminOutcome(null, UpdateAdminStatus.NotFound, null);
        }

        if (request.Email is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return new UpdateAdminOutcome(null, UpdateAdminStatus.EmailRequired, "Email is required.");
            }

            var email = request.Email.Trim();
            var normalizedEmail = email.ToUpperInvariant();
            if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail && u.Id != id, cancellationToken))
            {
                return new UpdateAdminOutcome(null, UpdateAdminStatus.DuplicateEmail, null);
            }

            user.Email = email;
            user.NormalizedEmail = normalizedEmail;
            user.UserName = email;
            user.NormalizedUserName = normalizedEmail;
        }

        if (request.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120)
            {
                return new UpdateAdminOutcome(null, UpdateAdminStatus.InvalidName, "Invalid name.");
            }

            user.DisplayName = request.Name.Trim();
        }

        if (request.RoleIds is not null)
        {
            var roleIds = AdminMappings.ParseRoleIds(request.RoleIds);
            if (!await AdminMappings.RolesExistAsync(db, roleIds, cancellationToken))
            {
                return new UpdateAdminOutcome(null, UpdateAdminStatus.MissingRoles, "One or more roles were not found.");
            }

            db.UserRoles.RemoveRange(user.UserRoles);
            foreach (var roleId in roleIds)
            {
                db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roleId });
            }
        }

        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var updated = await AdminMappings.LoadUsersQuery(db, archive: false)
            .FirstAsync(u => u.Id == id, cancellationToken);
        return new UpdateAdminOutcome(AdminMappings.ToResponse(updated), UpdateAdminStatus.Ok, null);
    }
}