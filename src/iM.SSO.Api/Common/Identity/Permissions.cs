namespace iM.SSO.Api.Common.Identity;

public static class Permissions
{
    public const string ClaimType = "permission";
    public const string All = "*";

    public const string AdminRead = "admin.read";
    public const string AdminWrite = "admin.write";
    public const string RoleRead = "role.read";
    public const string RoleWrite = "role.write";
    public const string ClientsRead = "clients.read";
    public const string ClientsManage = "clients.manage";
    public const string EventsRead = "events.read";
    public const string OperatorsManage = "operators.manage";

    public static readonly string[] Catalog =
    [
        AdminRead,
        AdminWrite,
        RoleRead,
        RoleWrite,
        ClientsRead,
        ClientsManage,
        EventsRead,
        OperatorsManage,
    ];

    /// <summary>Seed defaults only — runtime permissions come from DB assignments.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> SeedByRole =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [SystemRoles.Admin] = [All],
            [SystemRoles.Moderator] = [AdminRead, ClientsRead, ClientsManage, EventsRead, RoleRead],
        };

    public static bool IsKnown(string permission) =>
        permission == All
        || Catalog.Contains(permission, StringComparer.Ordinal);

    public static IReadOnlyList<string> NormalizeEffective(IEnumerable<string> permissions)
    {
        var set = new HashSet<string>(permissions, StringComparer.Ordinal);
        if (set.Contains(All))
        {
            return [All];
        }

        return set.OrderBy(p => p, StringComparer.Ordinal).ToArray();
    }

    public static IReadOnlyList<PermissionGroup> CatalogGroups()
    {
        return Catalog
            .Select(p =>
            {
                var dot = p.IndexOf('.');
                return dot < 0
                    ? (Resource: p, Action: string.Empty)
                    : (Resource: p[..dot], Action: p[(dot + 1)..]);
            })
            .GroupBy(x => x.Resource, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new PermissionGroup(
                g.Key,
                g.Select(x => x.Action).Where(a => a.Length > 0).OrderBy(a => a, StringComparer.Ordinal).ToArray()))
            .ToArray();
    }
}

public sealed record PermissionGroup(string Resource, IReadOnlyList<string> Actions);
