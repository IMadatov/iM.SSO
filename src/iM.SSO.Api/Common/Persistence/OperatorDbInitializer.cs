using iM.SSO.Api.Common.Identity;
using iM.SSO.Api.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Common.Persistence;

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
        db.Users.AddRange(
            CreateUser("admin", "admin@example.com", "Admin", SystemRoles.Admin, password, hasher, now),
            CreateUser("moderator", "moderator@example.com", "Moderator", SystemRoles.Moderator, password, hasher, now));

        await db.SaveChangesAsync(cancellationToken);
    }

    private static User CreateUser(
        string userName,
        string email,
        string displayName,
        string role,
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
            Role = role,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        return user;
    }
}
