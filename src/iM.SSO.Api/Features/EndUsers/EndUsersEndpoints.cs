using iM.SSO.Api.Common.Extensions;

namespace iM.SSO.Api.Features.EndUsers;

public sealed class EndUsersEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/end-users").WithTags("EndUsers");
        RegisterEndpoint.Map(group);
        EndUserSignInEndpoint.Map(group);
        EndUserGenerateEndpoint.Map(group);
        EndUserSignOutEndpoint.Map(group);
        EndUserMeEndpoint.Map(group);
    }
}
