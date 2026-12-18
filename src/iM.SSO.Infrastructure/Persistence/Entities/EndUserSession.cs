namespace iM.SSO.Infrastructure.Persistence.Entities;

public class EndUserSession
{
    public Guid Id { get; set; }
    public required string TokenHash { get; set; }
    public Guid EndUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;
}
