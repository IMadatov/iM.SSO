using iM.SSO.Api.Common.Extensions;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class AdminSessionsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/admins").WithTags("AdminOperators");
        ListAdminSessionsEndpoint.Map(group);
        RevokeAdminSessionsEndpoint.Map(group);
        RevokeAdminSessionEndpoint.Map(group);
    }
}
