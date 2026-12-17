using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace iM.SSO.Api.Tests;

public sealed class AuthWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"auth-tests-{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            foreach (var descriptor in services.Where(IsEfRegistration).ToList())
            {
                services.Remove(descriptor);
            }

            foreach (var descriptor in services.Where(IsRedisCacheRegistration).ToList())
            {
                services.Remove(descriptor);
            }

            services.AddDistributedMemoryCache();

            services.AddHttpContextAccessor();
            services.TryAddSingleton(TimeProvider.System);
            services.TryAddSingleton<AuditSaveChangesInterceptor>();
            services.TryAddSingleton<IDbContextOptionsConfiguration<AppDbContext>, AuditInterceptorDbContextConfiguration>();

            services.AddDbContext<AppDbContext>((sp, options) =>
                options.UseInMemoryDatabase(_dbName)
                    .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));
        });
    }

    private static bool IsEfRegistration(ServiceDescriptor d) =>
        d.ServiceType == typeof(DbContextOptions)
        || (d.ServiceType.IsGenericType
            && d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>))
        || d.ServiceType.FullName?.Contains("EntityFrameworkCore", StringComparison.Ordinal) == true
           && d.ServiceType.FullName.Contains("AppDbContext", StringComparison.Ordinal);

    private static bool IsRedisCacheRegistration(ServiceDescriptor d)
    {
        if (d.ServiceType == typeof(IDistributedCache))
        {
            return true;
        }

        var fullName = d.ServiceType.FullName ?? string.Empty;
        return fullName.Contains("StackExchange.Redis", StringComparison.Ordinal)
               || fullName.Contains("Redis", StringComparison.Ordinal)
                  && fullName.Contains("Aspire", StringComparison.Ordinal);
    }
}
