namespace iM.SSO.Api.Features.Admin.Admins;

public sealed record AdminResponse(
    string Id,
    string Email,
    string Name,
    bool IsBlocked,
    DateTimeOffset? LastLoginAt,
    IReadOnlyList<string> RoleIds,
    IReadOnlyList<RoleSummary> Roles,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt);
