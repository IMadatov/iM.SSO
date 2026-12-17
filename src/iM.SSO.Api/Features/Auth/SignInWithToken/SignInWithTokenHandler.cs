using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Features.Auth.SignInWithToken;

public sealed class SignInWithTokenHandler(IOperatorTokenService tokens)
{
    public async Task<TokenResponse?> HandleAsync(SignInWithTokenRequest request, CancellationToken cancellationToken)
    {
        var pair = await tokens.ReissueFromAccessAsync(request.AccessToken, cancellationToken);
        return pair is null ? null : AuthMappings.ToResponse(pair);
    }
}
