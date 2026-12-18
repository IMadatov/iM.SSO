using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace iM.SSO.Api.Tests;

public sealed class MigratorSmokeTests
{
    private static readonly string[] ExpectedMigrations =
    [
        "20261214135323_AddOperatorAuthBaseline",
        "20261215044004_SeparateRoleIdentity",
        "20261215091914_AddApplicationClients",
        "20261216135950_AddEndUsers",
        "20261218045957_AddEndUserAuthorizationCodes",
        "20261218053448_AddEndUserSessions",
    ];

    [Fact]
    public void Migrator_project_exists()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "iM.SSO.Migrator", "iM.SSO.Migrator.csproj"));

        Assert.True(File.Exists(path), path);
    }

    [Fact]
    public void Host_can_resolve_AppDbContext_and_lists_known_migrations()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(
                "Host=127.0.0.1;Database=sso_migrator_smoke;Username=unused;Password=unused"));

        using var host = builder.Build();
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(ExpectedMigrations, db.Database.GetMigrations());
    }
}
