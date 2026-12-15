using iM.SSO.Api.Common.Persistence.Entities;

namespace iM.SSO.Api.Common.Security;

public interface IOperatorTokenService
{
    Task<TokenPairResult> IssueAsync(User user, Guid? sessionId = null, CancellationToken cancellationToken = default);

    Task<TokenPairResult?> RotateAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task<TokenPairResult?> ReissueFromAccessAsync(string accessToken, CancellationToken cancellationToken = default);

    Task<bool> RevokeSessionAsync(string accessToken, CancellationToken cancellationToken = default);

    Task RevokeAllSessionsForUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
