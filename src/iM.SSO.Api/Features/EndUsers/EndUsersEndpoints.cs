using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Features.EndUsers.Register;

namespace iM.SSO.Api.Features.EndUsers;

public sealed class EndUsersEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/end-users").WithTags("EndUsers");
        RegisterEndpoint.Map(group);
    }
}
