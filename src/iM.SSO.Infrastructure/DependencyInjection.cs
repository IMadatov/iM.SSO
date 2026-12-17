using iM.SSO.Infrastructure.Caching;
using iM.SSO.Infrastructure.Identity;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Persistence.Interceptors;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AuditSaveChangesInterceptor>();
        services.AddSingleton<IDbContextOptionsConfiguration<AppDbContext>, AuditInterceptorDbContextConfiguration>();
        services.AddSingleton<ICacheManager, CacheManager>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<IPasswordHasher<ApplicationClient>, PasswordHasher<ApplicationClient>>();
        services.AddSingleton<IPasswordHasher<EndUser>, PasswordHasher<EndUser>>();
        services.AddScoped<IPermissionResolver, PermissionResolver>();
        services.AddScoped<IOperatorTokenService, OperatorTokenService>();
        return services;
    }
}
