using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Common.Persistence;

/// <summary>
/// Empty DbContext stub for Phase 0. Entities arrive with feature slices.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
