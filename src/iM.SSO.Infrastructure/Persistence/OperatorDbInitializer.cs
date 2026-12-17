using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Shared.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Infrastructure.Persistence;

public static class OperatorDbInitializer
{
    public const string DefaultPassword = "Qwerty123$";

    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        if (await db.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        var password = config["Seed:OperatorPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            password = DefaultPassword;
        }

        var now = DateTimeOffset.UtcNow;
        var rolesByName = new Dictionary<string, Role>(StringComparer.Ordinal);
        foreach (var (roleName, permissions) in Permissions.SeedByRole)
        {
            var role = new Role
            {
                Id = Guid.NewGuid(),
                Name = roleName,
                NormalizedName = roleName.ToUpperInvariant(),
                CreatedAt = now,
                UpdatedAt = now,
            };
            foreach (var permission in permissions)
            {
                role.Permissions.Add(new RolePermission
                {
                    RoleId = role.Id,
                    Permission = permission,
                });
            }

            db.Roles.Add(role);
            rolesByName[roleName] = role;
        }

        var admin = CreateUser("admin", "admin@example.com", "Admin", password, hasher, now);
        var moderator = CreateUser("moderator", "moderator@example.com", "Moderator", password, hasher, now);
        db.Users.AddRange(admin, moderator);
        db.UserRoles.AddRange(
            new UserRole { UserId = admin.Id, RoleId = rolesByName[SystemRoles.Admin].Id },
            new UserRole { UserId = moderator.Id, RoleId = rolesByName[SystemRoles.Moderator].Id });

        await db.SaveChangesAsync(cancellationToken);
    }

    private static User CreateUser(
        string userName,
        string email,
        string displayName,
        string password,
        IPasswordHasher<User> hasher,
        DateTimeOffset now)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            DisplayName = displayName,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        return user;
    }
}
