using iM.SSO.Api.Common.Caching;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace iM.SSO.Api.Tests;

public sealed class CacheManagerTests
{
    [Fact]
    public void BuildKey_uses_scheme_with_normalized_segments()
    {
        var manager = CreateManager(environmentName: "Development");

        var key = manager.BuildKey(" Admin ", "User", "AbC-123");

        Assert.Equal("iM.SSO:development:admin:user:abc-123", key);
        Assert.Equal("iM.SSO:development", manager.EnvironmentTag);
        Assert.Equal("iM.SSO:development:admin", manager.ModuleTag("Admin"));
        Assert.Equal("iM.SSO:development:admin:user", manager.EntityTag("Admin", "User"));
    }

    [Fact]
    public void BuildKey_rejects_colon_in_segment()
    {
        var manager = CreateManager();

        var ex = Assert.Throws<ArgumentException>(() => manager.BuildKey("admin:x", "user", "1"));
        Assert.Equal("module", ex.ParamName);
    }

    [Fact]
    public async Task GetOrCreate_caches_value_and_Remove_evicts()
    {
        var manager = CreateManager();
        var loads = 0;

        var first = await manager.GetOrCreateAsync(
            "admin",
            "user",
            "1",
            _ =>
            {
                loads++;
                return ValueTask.FromResult("v1");
            });

        var second = await manager.GetOrCreateAsync(
            "admin",
            "user",
            "1",
            _ =>
            {
                loads++;
                return ValueTask.FromResult("v2");
            });

        Assert.Equal("v1", first);
        Assert.Equal("v1", second);
        Assert.Equal(1, loads);

        await manager.RemoveAsync("admin", "user", "1");

        var third = await manager.GetOrCreateAsync(
            "admin",
            "user",
            "1",
            _ =>
            {
                loads++;
                return ValueTask.FromResult("v3");
            });

        Assert.Equal("v3", third);
        Assert.Equal(2, loads);
    }

    [Fact]
    public async Task InvalidateEntity_evicts_matching_entries_only()
    {
        var manager = CreateManager();

        await manager.GetOrCreateAsync("admin", "user", "1", _ => ValueTask.FromResult("u1"));
        await manager.GetOrCreateAsync("admin", "user", "2", _ => ValueTask.FromResult("u2"));
        await manager.GetOrCreateAsync("admin", "role", "1", _ => ValueTask.FromResult("r1"));

        await manager.InvalidateEntityAsync("admin", "user");

        var userLoads = 0;
        var roleLoads = 0;

        var user = await manager.GetOrCreateAsync(
            "admin",
            "user",
            "1",
            _ =>
            {
                userLoads++;
                return ValueTask.FromResult("u1-reload");
            });

        var role = await manager.GetOrCreateAsync(
            "admin",
            "role",
            "1",
            _ =>
            {
                roleLoads++;
                return ValueTask.FromResult("r1-reload");
            });

        Assert.Equal("u1-reload", user);
        Assert.Equal(1, userLoads);
        Assert.Equal("r1", role);
        Assert.Equal(0, roleLoads);
    }

    [Fact]
    public async Task InvalidateModule_evicts_all_module_entries()
    {
        var manager = CreateManager();

        await manager.GetOrCreateAsync("admin", "user", "1", _ => ValueTask.FromResult("u1"));
        await manager.GetOrCreateAsync("auth", "session", "1", _ => ValueTask.FromResult("s1"));

        await manager.InvalidateModuleAsync("admin");

        var adminLoads = 0;
        var authLoads = 0;

        var admin = await manager.GetOrCreateAsync(
            "admin",
            "user",
            "1",
            _ =>
            {
                adminLoads++;
                return ValueTask.FromResult("u1-reload");
            });

        var auth = await manager.GetOrCreateAsync(
            "auth",
            "session",
            "1",
            _ =>
            {
                authLoads++;
                return ValueTask.FromResult("s1-reload");
            });

        Assert.Equal("u1-reload", admin);
        Assert.Equal(1, adminLoads);
        Assert.Equal("s1", auth);
        Assert.Equal(0, authLoads);
    }

    private static ICacheManager CreateManager(string environmentName = "Development")
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDistributedMemoryCache();
        services.AddHybridCache();
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment(environmentName));
        services.AddSingleton<ICacheManager, CacheManager>();
        return services.BuildServiceProvider().GetRequiredService<ICacheManager>();
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "iM.SSO.Api.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
