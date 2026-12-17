using iM.SSO.Shared.Auth;

namespace iM.SSO.Api.Features.Admin.Roles.ListPermissionCatalog;

public sealed class ListPermissionCatalogHandler
{
    public IReadOnlyList<PermissionGroup> Handle() => Permissions.CatalogGroups();
}
