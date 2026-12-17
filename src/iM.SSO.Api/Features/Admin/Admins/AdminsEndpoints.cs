using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Features.Admin.Admins.CreateAdmin;
using iM.SSO.Api.Features.Admin.Admins.DeleteAdmin;
using iM.SSO.Api.Features.Admin.Admins.GetAdmin;
using iM.SSO.Api.Features.Admin.Admins.GetArchivedAdmin;
using iM.SSO.Api.Features.Admin.Admins.ListAdmins;
using iM.SSO.Api.Features.Admin.Admins.PaginateAdmins;
using iM.SSO.Api.Features.Admin.Admins.PaginateArchivedAdmins;
using iM.SSO.Api.Features.Admin.Admins.RepairAdmin;
using iM.SSO.Api.Features.Admin.Admins.UpdateAdmin;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class AdminsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/admins").WithTags("AdminOperators");
        ListAdminsEndpoint.Map(group);
        PaginateAdminsEndpoint.Map(group);
        PaginateArchivedAdminsEndpoint.Map(group);
        GetAdminEndpoint.Map(group);
        GetArchivedAdminEndpoint.Map(group);
        CreateAdminEndpoint.Map(group);
        UpdateAdminEndpoint.Map(group);
        DeleteAdminEndpoint.Map(group);
        RepairAdminEndpoint.Map(group);
    }
}
