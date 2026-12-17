using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Features.Auth.SignOut;

public sealed class SignOutHandler(IOperatorTokenService tokens)
{
    public Task<bool> HandleAsync(string accessToken, CancellationToken cancellationToken) =>
        tokens.RevokeSessionAsync(accessToken, cancellationToken);
}
