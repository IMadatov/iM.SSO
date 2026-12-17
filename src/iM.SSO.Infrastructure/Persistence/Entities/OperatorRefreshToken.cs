namespace iM.SSO.Infrastructure.Persistence.Entities;

public class OperatorRefreshToken : EntityBase
{
    public Guid UserId { get; set; }
    public Guid SessionId { get; set; }
    public required string TokenHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedByTokenId { get; set; }

    public bool IsActive(DateTimeOffset now) =>
        !IsDeleted && RevokedAt is null && ExpiresAt > now;
}
