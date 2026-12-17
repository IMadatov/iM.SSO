namespace iM.SSO.Infrastructure.Persistence.Entities;

public class EndUserSignInLog
{
    public Guid Id { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public Guid EndUserId { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public bool Succeeded { get; set; }
    public string? FailureReason { get; set; }
}
