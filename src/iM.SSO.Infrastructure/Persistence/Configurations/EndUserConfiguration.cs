using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iM.SSO.Infrastructure.Persistence.Configurations;

public sealed class EndUserConfiguration : IEntityTypeConfiguration<EndUser>
{
    public void Configure(EntityTypeBuilder<EndUser> builder)
    {
        builder.ToTable("end_users");

        builder.Property(x => x.UserName).HasMaxLength(128).IsRequired();
        builder.Property(x => x.NormalizedUserName).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.NormalizedUserName).IsUnique();

        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        builder.HasIndex(x => x.NormalizedEmail).IsUnique();

        builder.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        builder.Property(x => x.DisplayName).HasMaxLength(256).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
    }
}