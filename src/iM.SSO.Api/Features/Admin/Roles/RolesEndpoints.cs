using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Features.Admin.Roles.CreateRole;
using iM.SSO.Api.Features.Admin.Roles.DeleteRole;
using iM.SSO.Api.Features.Admin.Roles.GetArchivedRole;
using iM.SSO.Api.Features.Admin.Roles.GetRole;
using iM.SSO.Api.Features.Admin.Roles.ListPermissionCatalog;
using iM.SSO.Api.Features.Admin.Roles.ListRoles;
using iM.SSO.Api.Features.Admin.Roles.PaginateArchivedRoles;
using iM.SSO.Api.Features.Admin.Roles.PaginateRoles;
using iM.SSO.Api.Features.Admin.Roles.RepairRole;
using iM.SSO.Api.Features.Admin.Roles.UpdateRole;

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
