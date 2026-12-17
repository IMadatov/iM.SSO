using iM.SSO.Infrastructure.Identity;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Shared.Auth;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Tests;

public sealed class PermissionResolverTests
{
    [Fact]
    public async Task GetEffectivePermissions_unions_role_and_user_permissions()
    {
        await using var db = CreateDb();
        var now = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();

        db.Users.Add(new User
        {
            Id = userId,
            UserName = "u",
            NormalizedUserName = "U",
            Email = "u@example.com",
            NormalizedEmail = "U@EXAMPLE.COM",
            DisplayName = "U",
            PasswordHash = "x",
            CreatedAt = now,
            UpdatedAt = now,
        });
        db.Roles.Add(new Role
        {
            Id = roleId,
            Name = "Custom",
            NormalizedName = "CUSTOM",
            CreatedAt = now,
            UpdatedAt = now,
            Permissions =
            [
                new RolePermission { RoleId = roleId, Permission = Permissions.AdminRead },
                new RolePermission { RoleId = roleId, Permission = Permissions.EventsRead },
            ],
        });
        db.UserRoles.Add(new UserRole { UserId = userId, RoleId = roleId });
        db.UserPermissions.Add(new UserPermission { UserId = userId, Permission = Permissions.RoleRead });
        await db.SaveChangesAsync();

        var resolver = new PermissionResolver(db);
        var permissions = await resolver.GetEffectivePermissionsAsync(userId);

        Assert.Equal(
            [Permissions.AdminRead, Permissions.EventsRead, Permissions.RoleRead],
            permissions);
    }

    [Fact]
    public async Task GetEffectivePermissions_collapses_to_wildcard()
    {
        await using var db = CreateDb();
        var now = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();

        db.Users.Add(new User
        {
            Id = userId,
            UserName = "a",
            NormalizedUserName = "A",
            Email = "a@example.com",
            NormalizedEmail = "A@EXAMPLE.COM",
            DisplayName = "A",
            PasswordHash = "x",
            CreatedAt = now,
            UpdatedAt = now,
        });
        db.Roles.Add(new Role
        {
            Id = roleId,
            Name = SystemRoles.Admin,
            NormalizedName = "ADMIN",
            CreatedAt = now,
            UpdatedAt = now,
            Permissions = [new RolePermission { RoleId = roleId, Permission = Permissions.All }],
        });
        db.UserRoles.Add(new UserRole { UserId = userId, RoleId = roleId });
        db.UserPermissions.Add(new UserPermission { UserId = userId, Permission = Permissions.AdminRead });
        await db.SaveChangesAsync();

        var resolver = new PermissionResolver(db);
        var permissions = await resolver.GetEffectivePermissionsAsync(userId);

        Assert.Equal([Permissions.All], permissions);
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"perm-resolver-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }
}
