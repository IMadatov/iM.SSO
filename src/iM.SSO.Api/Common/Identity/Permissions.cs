namespace iM.SSO.Api.Common.Identity;

public static class Permissions
{
    public const string ClaimType = "permission";
    public const string All = "*";

    public const string AdminRead = "admin.read";
    public const string AdminWrite = "admin.write";
    public const string ClientsManage = "clients.manage";
    public const string EventsRead = "events.read";
    public const string OperatorsManage = "operators.manage";

    public static readonly string[] Catalog =
    [
        AdminRead,
        AdminWrite,
        ClientsManage,
        EventsRead,
        OperatorsManage,
    ];

    public static readonly IReadOnlyDictionary<string, string[]> ByRole =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [SystemRoles.Admin] = [All],
            [SystemRoles.Moderator] = [AdminRead, ClientsManage, EventsRead],
        };

    public static IReadOnlyList<string> ForRole(string role) =>
        ByRole.TryGetValue(role, out var permissions) ? permissions : [];
}
