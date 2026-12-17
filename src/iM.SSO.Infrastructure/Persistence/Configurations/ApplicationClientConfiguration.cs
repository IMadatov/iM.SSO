using System.Text.Json;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iM.SSO.Infrastructure.Persistence.Configurations;

public sealed class ApplicationClientConfiguration : IEntityTypeConfiguration<ApplicationClient>
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    public void Configure(EntityTypeBuilder<ApplicationClient> builder)
    {
        builder.ToTable("application_clients");
        builder.Property(x => x.ClientId).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.ClientId).IsUnique();
        builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
        builder.Property(x => x.ClientSecretHash).HasMaxLength(512).IsRequired();
        var redirectUris = builder.Property(x => x.RedirectUris)
            .HasColumnType("jsonb")
            .IsRequired()
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<List<string>>(v, JsonOptions) ?? new List<string>());
        redirectUris.Metadata.SetValueComparer(new ValueComparer<List<string>>(
            (a, b) => (a == null && b == null) || (a != null && b != null && a.SequenceEqual(b)),
            v => v.Aggregate(0, (h, s) => HashCode.Combine(h, s.GetHashCode())),
            v => v.ToList()));
        builder.Property(x => x.RequestsPerSecond).IsRequired();
        builder.Property(x => x.IsEnabled).IsRequired();
    }
}