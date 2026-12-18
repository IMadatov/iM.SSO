using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iM.SSO.Infrastructure.Persistence.Configurations;

public sealed class EndUserAuthorizationCodeConfiguration : IEntityTypeConfiguration<EndUserAuthorizationCode>
{
    public void Configure(EntityTypeBuilder<EndUserAuthorizationCode> builder)
    {
        builder.ToTable("end_user_authorization_codes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CodeHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.CodeHash).IsUnique();
        builder.Property(x => x.EndUserId).IsRequired();
        builder.Property(x => x.ClientId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.RedirectUri).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ExpiresAt).IsRequired();
        builder.Property(x => x.ConsumedAt).IsConcurrencyToken();

        builder.HasIndex(x => x.EndUserId);

        builder.HasOne<EndUser>()
            .WithMany()
            .HasForeignKey(x => x.EndUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();
    }
}
