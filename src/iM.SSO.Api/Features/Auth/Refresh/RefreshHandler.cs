using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Features.Auth.Refresh;

public sealed class RefreshHandler(IOperatorTokenService tokens)
{
    public async Task<TokenResponse?> HandleAsync(RefreshRequest request, CancellationToken cancellationToken)
    {
        var pair = await tokens.RotateAsync(request.RefreshToken, cancellationToken);
        return pair is null ? null : AuthMappings.ToResponse(pair);
    }
}
