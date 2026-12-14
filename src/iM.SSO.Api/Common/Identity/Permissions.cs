namespace iM.SSO.Api.Common.Identity;

public static class Permissions
{
    public const string ClaimType = "permission";

    public const string OperatorsManage = "operators.manage";
    public const string ClientsManage = "clients.manage";
    public const string EventsRead = "events.read";

    public static readonly string[] All =
    [
        OperatorsManage,
        ClientsManage,
        EventsRead,
    ];

    public static readonly IReadOnlyDictionary<string, string[]> ByRole =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [SystemRoles.Admin] = All,
            [SystemRoles.Moderator] = [ClientsManage, EventsRead],
        };
}
