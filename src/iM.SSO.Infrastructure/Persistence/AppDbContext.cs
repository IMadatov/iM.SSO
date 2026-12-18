using System.Linq.Expressions;
using System.Reflection;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace iM.SSO.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
    public DbSet<OperatorRefreshToken> OperatorRefreshTokens => Set<OperatorRefreshToken>();
    public DbSet<ApplicationClient> ApplicationClients => Set<ApplicationClient>();
    public DbSet<EndUser> EndUsers => Set<EndUser>();
    public DbSet<EndUserSignInLog> EndUserSignInLogs => Set<EndUserSignInLog>();
    public DbSet<EndUserAuthorizationCode> EndUserAuthorizationCodes => Set<EndUserAuthorizationCode>();
    public DbSet<EndUserSession> EndUserSessions => Set<EndUserSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        ApplyEntityBaseConventions(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    private static void ApplyEntityBaseConventions(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (clrType.IsAbstract || !IsEntityBase(clrType))
            {
                continue;
            }

            ConfigureAuditStringLengths(entityType);

            var method = typeof(AppDbContext)
                .GetMethod(nameof(SetSoftDeleteFilter), BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(clrType);
            method.Invoke(null, [modelBuilder]);
        }
    }

    private static bool IsEntityBase(Type type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current == typeof(EntityBase))
            {
                return true;
            }

            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(EntityBase<>))
            {
                return true;
            }
        }

        return false;
    }

    private static void ConfigureAuditStringLengths(IMutableEntityType entityType)
    {
        var createdBy = entityType.FindProperty(nameof(EntityBase.CreatedBy));
        if (createdBy is not null)
        {
            createdBy.SetMaxLength(256);
        }

        var updatedBy = entityType.FindProperty(nameof(EntityBase.UpdatedBy));
        if (updatedBy is not null)
        {
            updatedBy.SetMaxLength(256);
        }
    }

    private static void SetSoftDeleteFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(CreateSoftDeleteFilter<TEntity>());
    }

    private static Expression<Func<TEntity, bool>> CreateSoftDeleteFilter<TEntity>()
        where TEntity : class
    {
        var parameter = Expression.Parameter(typeof(TEntity), "e");
        var property = Expression.Property(parameter, nameof(EntityBase.IsDeleted));
        var condition = Expression.Equal(property, Expression.Constant(false));
        return Expression.Lambda<Func<TEntity, bool>>(condition, parameter);
    }
}
