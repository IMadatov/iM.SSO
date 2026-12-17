namespace iM.SSO.Infrastructure.Persistence.Entities;

public class UserPermission
{
    public Guid UserId { get; set; }
    public string Permission { get; set; } = string.Empty;

    public User User { get; set; } = null!;
}
