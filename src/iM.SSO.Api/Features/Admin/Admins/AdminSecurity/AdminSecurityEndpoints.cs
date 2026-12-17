using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminBlocked;
using iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminPassword;
using iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminRoles;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity;

public sealed class AdminSecurityEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/admins").WithTags("AdminOperators");
        SetAdminBlockedEndpoint.Map(group);
        SetAdminRolesEndpoint.Map(group);
        SetAdminPasswordEndpoint.Map(group);
    }
}
