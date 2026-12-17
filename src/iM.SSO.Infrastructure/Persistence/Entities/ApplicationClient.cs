namespace iM.SSO.Infrastructure.Persistence.Entities;

public class ApplicationClient : EntityBase
{
    public string ClientId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ClientSecretHash { get; set; } = string.Empty;
    public List<string> RedirectUris { get; set; } = [];
    public int RequestsPerSecond { get; set; } = 10;
    public bool IsEnabled { get; set; } = true;
}