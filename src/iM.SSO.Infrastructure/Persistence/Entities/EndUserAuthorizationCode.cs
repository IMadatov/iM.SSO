namespace iM.SSO.Infrastructure.Persistence.Entities;

public class EndUserAuthorizationCode
{
    public Guid Id { get; set; }
    public required string CodeHash { get; set; }
    public Guid EndUserId { get; set; }
    public required string ClientId { get; set; }
    public required string RedirectUri { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}
