using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace iM.SSO.Api.Tests;

public sealed class AuditSaveChangesInterceptorTests
{
    [Fact]
    public async Task Added_entity_gets_timestamps_and_actor()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));
        await using var db = CreateDb(clock, userId: "user-1");

        db.Roles.Add(new Role
        {
            Id = Guid.NewGuid(),
            Name = "Ops",
            NormalizedName = "OPS",
        });
        await db.SaveChangesAsync();

        var role = Assert.Single(db.Roles);
        Assert.Equal(clock.GetUtcNow(), role.CreatedAt);
        Assert.Equal(clock.GetUtcNow(), role.UpdatedAt);
        Assert.Equal("user-1", role.CreatedBy);
        Assert.Equal("user-1", role.UpdatedBy);
    }

    [Fact]
    public async Task Modified_entity_updates_Updated_fields_only()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));
        await using var db = CreateDb(clock, userId: "user-1");

        var role = new Role
        {
            Id = Guid.NewGuid(),
            Name = "Ops",
            NormalizedName = "OPS",
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var createdAt = role.CreatedAt;
        var createdBy = role.CreatedBy;
        clock.SetUtcNow(clock.GetUtcNow().AddHours(1));

        role.Name = "Operations";
        role.NormalizedName = "OPERATIONS";
        await db.SaveChangesAsync();

        Assert.Equal(createdAt, role.CreatedAt);
        Assert.Equal(createdBy, role.CreatedBy);
        Assert.Equal(clock.GetUtcNow(), role.UpdatedAt);
        Assert.Equal("user-1", role.UpdatedBy);
    }

    private static AppDbContext CreateDb(TimeProvider clock, string? userId)
    {
        var accessor = new HttpContextAccessor
        {
            HttpContext = userId is null
                ? new DefaultHttpContext()
                : new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, userId),
                    ], authenticationType: "Test")),
                },
        };

        var interceptor = new AuditSaveChangesInterceptor(clock, accessor);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"audit-{Guid.NewGuid():N}")
            .AddInterceptors(interceptor)
            .Options;
        return new AppDbContext(options);
    }

    private sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _utc = start;

        public override DateTimeOffset GetUtcNow() => _utc;

        public void SetUtcNow(DateTimeOffset value) => _utc = value;
    }
}
