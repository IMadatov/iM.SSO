using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.CreateAdmin;

public enum CreateAdminStatus
{
    Created,
    DuplicateEmail,
    MissingRoles,
}

public sealed record CreateAdminOutcome(AdminResponse? Admin, CreateAdminStatus Status);

public sealed class CreateAdminHandler(AppDbContext db, IPasswordHasher<User> hasher)
{
    public async Task<CreateAdminOutcome> HandleAsync(AdminCreateRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return new CreateAdminOutcome(null, CreateAdminStatus.DuplicateEmail);
        }

        var roleIds = AdminMappings.ParseRoleIds(request.RoleIds);
        if (!await AdminMappings.RolesExistAsync(db, roleIds, cancellationToken))
        {
            return new CreateAdminOutcome(null, CreateAdminStatus.MissingRoles);
        }

        var now = DateTimeOffset.UtcNow;
        var userName = email;
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = normalizedEmail,
            DisplayName = request.Name.Trim(),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        foreach (var roleId in roleIds)
        {
            db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roleId });
        }

        await db.SaveChangesAsync(cancellationToken);

        var created = await AdminMappings.LoadUsersQuery(db, archive: false)
            .FirstAsync(u => u.Id == user.Id, cancellationToken);
        return new CreateAdminOutcome(AdminMappings.ToResponse(created), CreateAdminStatus.Created);
    }
}