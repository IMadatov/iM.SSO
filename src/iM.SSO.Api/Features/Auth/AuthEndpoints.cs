using iM.SSO.Api.Common.Extensions;

namespace iM.SSO.Api.Features.Auth;

public sealed class AuthEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("OperatorAuth");
        SignInEndpoint.Map(group);
        RefreshEndpoint.Map(group);
        SignInWithTokenEndpoint.Map(group);
        SignOutEndpoint.Map(group);
        MeEndpoint.Map(group);
        ForgotPasswordEndpoint.Map(group);
        ResetPasswordEndpoint.Map(group);
    }
}
