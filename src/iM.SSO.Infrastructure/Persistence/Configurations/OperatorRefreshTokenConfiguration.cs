using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iM.SSO.Infrastructure.Persistence.Configurations;

public sealed class OperatorRefreshTokenConfiguration : IEntityTypeConfiguration<OperatorRefreshToken>
{
    public void Configure(EntityTypeBuilder<OperatorRefreshToken> builder)
    {
        builder.ToTable("operator_refresh_tokens");

        builder.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => x.UserId);
        builder.HasIndex(x => x.SessionId);
        builder.Property(x => x.SessionId).IsRequired();
        builder.Property(x => x.ExpiresAt).IsRequired();
    }
}
