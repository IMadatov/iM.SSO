using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

public sealed class EndUserTablesTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;

    public EndUserTablesTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public void EndUser_unique_indexes_cover_normalized_username_and_email_without_filter()
    {
        _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = db.Model.FindEntityType(typeof(EndUser));
        Assert.NotNull(entity);
        Assert.Equal("end_users", entity.GetTableName());

        var userName = Assert.Single(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["NormalizedUserName"]));
        Assert.True(userName.IsUnique);
        Assert.True(string.IsNullOrEmpty(userName.GetFilter()));

        var email = Assert.Single(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["NormalizedEmail"]));
        Assert.True(email.IsUnique);
        Assert.True(string.IsNullOrEmpty(email.GetFilter()));

        Assert.Null(entity.FindProperty("LastLoginAt"));
    }

    [Fact]
    public async Task Sign_in_log_persists_with_end_user_fk()
    {
        _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTimeOffset.UtcNow;
        var endUser = new EndUser
        {
            Id = Guid.NewGuid(),
            UserName = "pat",
            NormalizedUserName = "PAT",
            Email = "pat@example.com",
            NormalizedEmail = "PAT@EXAMPLE.COM",
            PasswordHash = "hash",
            DisplayName = "Pat",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.EndUsers.Add(endUser);
        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = Guid.NewGuid(),
            OccurredAt = now,
            EndUserId = endUser.Id,
            ClientId = "imssocid-hr-portal-example",
            IpAddress = "203.0.113.10",
            Succeeded = true,
            FailureReason = null,
        });
        await db.SaveChangesAsync();

        var log = Assert.Single(db.EndUserSignInLogs.Where(x => x.EndUserId == endUser.Id));
        Assert.True(log.Succeeded);
        Assert.Equal("imssocid-hr-portal-example", log.ClientId);
        Assert.Equal("203.0.113.10", log.IpAddress);
        Assert.Null(log.FailureReason);
    }

    [Fact]
    public async Task Sign_in_log_persists_failed_attempt_for_existing_end_user()
    {
        _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTimeOffset.UtcNow;
        var endUser = new EndUser
        {
            Id = Guid.NewGuid(),
            UserName = "sam",
            NormalizedUserName = "SAM",
            Email = "sam@example.com",
            NormalizedEmail = "SAM@EXAMPLE.COM",
            PasswordHash = "hash",
            DisplayName = "Sam",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.EndUsers.Add(endUser);

        var id = Guid.NewGuid();
        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = id,
            OccurredAt = now,
            EndUserId = endUser.Id,
            ClientId = "unknown-client",
            IpAddress = "198.51.100.20",
            Succeeded = false,
            FailureReason = "bad_password",
        });
        await db.SaveChangesAsync();

        var log = await db.EndUserSignInLogs.SingleAsync(x => x.Id == id);
        Assert.Equal(endUser.Id, log.EndUserId);
        Assert.False(log.Succeeded);
        Assert.Equal("bad_password", log.FailureReason);
        Assert.Equal("unknown-client", log.ClientId);
    }

    [Fact]
    public void Sign_in_log_fk_is_required_and_restricts_end_user_delete()
    {
        _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = db.Model.FindEntityType(typeof(EndUserSignInLog));
        Assert.NotNull(entity);
        Assert.Equal("end_user_sign_in_logs", entity.GetTableName());
        Assert.Null(entity.FindProperty("UserName"));

        var endUserId = entity.FindProperty(nameof(EndUserSignInLog.EndUserId));
        Assert.NotNull(endUserId);
        Assert.False(endUserId.IsNullable);

        var fk = Assert.Single(entity.GetForeignKeys());
        Assert.Equal(typeof(EndUser), fk.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);
        Assert.True(fk.IsRequired);

        Assert.Contains(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["EndUserId"]));
        Assert.Contains(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["OccurredAt"]));
    }

    [Fact]
    public async Task Host_start_leaves_end_user_tables_empty()
    {
        using var factory = new AuthWebApplicationFactory();
        factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(0, await db.EndUsers.IgnoreQueryFilters().CountAsync());
        Assert.Equal(0, await db.EndUserSignInLogs.CountAsync());
        Assert.True(await db.Users.AnyAsync());
    }

    [Fact]
    public void End_user_password_hasher_is_registered()
    {
        _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var hasher = scope.ServiceProvider.GetService<Microsoft.AspNetCore.Identity.IPasswordHasher<EndUser>>();
        Assert.NotNull(hasher);
    }

    [Fact]
    public void Authorization_code_table_has_unique_hash_and_restricted_end_user_fk()
    {
        _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = db.Model.FindEntityType(typeof(EndUserAuthorizationCode));
        Assert.NotNull(entity);
        Assert.Equal("end_user_authorization_codes", entity.GetTableName());

        var hash = Assert.Single(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["CodeHash"]));
        Assert.True(hash.IsUnique);
        Assert.Contains(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["EndUserId"]));

        Assert.Equal(128, entity.FindProperty(nameof(EndUserAuthorizationCode.CodeHash))!.GetMaxLength());
        Assert.Equal(128, entity.FindProperty(nameof(EndUserAuthorizationCode.ClientId))!.GetMaxLength());
        Assert.Equal(2048, entity.FindProperty(nameof(EndUserAuthorizationCode.RedirectUri))!.GetMaxLength());
        Assert.False(entity.FindProperty(nameof(EndUserAuthorizationCode.ClientId))!.IsNullable);
        Assert.False(entity.FindProperty(nameof(EndUserAuthorizationCode.RedirectUri))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(EndUserAuthorizationCode.ConsumedAt))!.IsNullable);
        Assert.Null(entity.FindProperty("IsDeleted"));

        var fk = Assert.Single(entity.GetForeignKeys());
        Assert.Equal(typeof(EndUser), fk.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);
        Assert.True(fk.IsRequired);
    }

    [Fact]
    public void Session_table_has_unique_hash_and_restricted_end_user_fk()
    {
        _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = db.Model.FindEntityType(typeof(EndUserSession));
        Assert.NotNull(entity);
        Assert.Equal("end_user_sessions", entity.GetTableName());

        var hash = Assert.Single(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["TokenHash"]));
        Assert.True(hash.IsUnique);
        Assert.Contains(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["EndUserId"]));

        Assert.Equal(128, entity.FindProperty(nameof(EndUserSession.TokenHash))!.GetMaxLength());
        Assert.True(entity.FindProperty(nameof(EndUserSession.RevokedAt))!.IsNullable);
        Assert.Null(entity.FindProperty("IsDeleted"));

        var fk = Assert.Single(entity.GetForeignKeys());
        Assert.Equal(typeof(EndUser), fk.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);
        Assert.True(fk.IsRequired);
    }

    [Fact]
    public async Task Sign_in_log_client_id_is_optional()
    {
        _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var clientId = db.Model.FindEntityType(typeof(EndUserSignInLog))!
            .FindProperty(nameof(EndUserSignInLog.ClientId))!;
        Assert.True(clientId.IsNullable);
        Assert.Equal(128, clientId.GetMaxLength());

        var now = DateTimeOffset.UtcNow;
        var endUser = new EndUser
        {
            Id = Guid.NewGuid(),
            UserName = "noclient",
            NormalizedUserName = "NOCLIENT",
            Email = "noclient@example.com",
            NormalizedEmail = "NOCLIENT@EXAMPLE.COM",
            PasswordHash = "hash",
            DisplayName = "No Client",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.EndUsers.Add(endUser);
        var id = Guid.NewGuid();
        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = id,
            OccurredAt = now,
            EndUserId = endUser.Id,
            ClientId = null,
            IpAddress = "203.0.113.30",
            Succeeded = true,
        });
        await db.SaveChangesAsync();

        var log = await db.EndUserSignInLogs.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Null(log.ClientId);
    }
}
