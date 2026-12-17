using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Features.Auth.ForgotPassword;
using iM.SSO.Api.Features.Auth.Me;
using iM.SSO.Api.Features.Auth.Refresh;
using iM.SSO.Api.Features.Auth.ResetPassword;
using iM.SSO.Api.Features.Auth.SignIn;
using iM.SSO.Api.Features.Auth.SignInWithToken;
using iM.SSO.Api.Features.Auth.SignOut;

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
