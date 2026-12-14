namespace iM.SSO.Api.Common.Security;

public sealed class TokenPairResult
{
    public required string AccessToken { get; init; }
    public required string RefreshToken { get; init; }
    public required int ExpiresIn { get; init; }
}
