using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iM.SSO.Infrastructure.Persistence.Configurations;

public sealed class EndUserSignInLogConfiguration : IEntityTypeConfiguration<EndUserSignInLog>
{
    public void Configure(EntityTypeBuilder<EndUserSignInLog> builder)
    {
        builder.ToTable("end_user_sign_in_logs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.EndUserId).IsRequired();
        builder.Property(x => x.ClientId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(45).IsRequired();
        builder.Property(x => x.Succeeded).IsRequired();
        builder.Property(x => x.FailureReason).HasMaxLength(64);

        builder.HasIndex(x => x.EndUserId);
        builder.HasIndex(x => x.OccurredAt);

        builder.HasOne<EndUser>()
            .WithMany()
            .HasForeignKey(x => x.EndUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();
    }
}
