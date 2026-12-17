using iM.SSO.Api.Common.Extensions;

namespace iM.SSO.Api.Features.Admin.Roles;

public sealed class RolesEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/roles").WithTags("AdminRoles");
        ListRolesEndpoint.Map(group);
        PaginateRolesEndpoint.Map(group);
        PaginateArchivedRolesEndpoint.Map(group);
        GetRoleEndpoint.Map(group);
        GetArchivedRoleEndpoint.Map(group);
        CreateRoleEndpoint.Map(group);
        UpdateRoleEndpoint.Map(group);
        DeleteRoleEndpoint.Map(group);
        RepairRoleEndpoint.Map(group);
        ListPermissionCatalogEndpoint.Map(app);
    }
}
