using iM.SSO.Api.Common.Extensions;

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
