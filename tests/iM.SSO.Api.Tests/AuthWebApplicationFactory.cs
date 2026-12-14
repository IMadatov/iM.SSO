using iM.SSO.Api.Common.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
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

            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase(_dbName));
        });
    }

    private static bool IsEfRegistration(ServiceDescriptor d) =>
        d.ServiceType == typeof(DbContextOptions)
        || (d.ServiceType.IsGenericType
            && d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>))
        || d.ServiceType.FullName?.Contains("EntityFrameworkCore", StringComparison.Ordinal) == true
           && d.ServiceType.FullName.Contains("AppDbContext", StringComparison.Ordinal);
}
