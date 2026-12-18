using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iM.SSO.Infrastructure.Persistence.Configurations;

public sealed class EndUserSessionConfiguration : IEntityTypeConfiguration<EndUserSession>
{
    public void Configure(EntityTypeBuilder<EndUserSession> builder)
    {
        builder.ToTable("end_user_sessions");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.Property(x => x.EndUserId).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ExpiresAt).IsRequired();

        builder.HasIndex(x => x.EndUserId);

        builder.HasOne<EndUser>()
            .WithMany()
            .HasForeignKey(x => x.EndUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();
    }
}
