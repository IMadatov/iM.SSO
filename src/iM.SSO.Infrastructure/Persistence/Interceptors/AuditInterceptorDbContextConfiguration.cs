using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace iM.SSO.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Wires <see cref="AuditSaveChangesInterceptor"/> into Aspire/EF <see cref="AppDbContext"/> options via DI.
/// </summary>
public sealed class AuditInterceptorDbContextConfiguration(AuditSaveChangesInterceptor interceptor)
    : IDbContextOptionsConfiguration<AppDbContext>
{
    public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder options) =>
        options.AddInterceptors(interceptor);
}
