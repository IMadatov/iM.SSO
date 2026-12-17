using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Features.Auth;

public sealed record TokenResponse(string AccessToken, string RefreshToken, int ExpiresIn);

public static class AuthMappings
{
    public static TokenResponse ToResponse(TokenPairResult pair) =>
        new(pair.AccessToken, pair.RefreshToken, pair.ExpiresIn);
}
