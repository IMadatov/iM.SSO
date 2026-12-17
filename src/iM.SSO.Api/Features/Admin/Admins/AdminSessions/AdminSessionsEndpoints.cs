using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Features.Admin.Admins.AdminSessions.ListAdminSessions;
using iM.SSO.Api.Features.Admin.Admins.AdminSessions.RevokeAdminSession;
using iM.SSO.Api.Features.Admin.Admins.AdminSessions.RevokeAdminSessions;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSessions;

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
