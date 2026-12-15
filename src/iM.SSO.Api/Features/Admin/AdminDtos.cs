namespace iM.SSO.Api.Features.Admin;

public sealed record RoleResponse(
    string Id,
    string Name,
    IReadOnlyList<string> Permissions,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt);

public sealed record RoleWriteRequest(string Name, IReadOnlyList<string>? Permissions);

public sealed record RoleSummary(string Id, string Name);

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

public sealed record AdminCreateRequest(
    string Email,
    string Name,
    string Password,
    IReadOnlyList<string>? RoleIds);

public sealed record AdminUpdateRequest(
    string? Email,
    string? Name,
    IReadOnlyList<string>? RoleIds);

public sealed record SetBlockedRequest(bool IsBlocked);

public sealed record SetRolesRequest(IReadOnlyList<string>? RoleIds);

public sealed record SetPasswordRequest(string Password);

public sealed record SessionResponse(
    string Id,
    string DeviceId,
    string? DeviceName,
    string? Platform,
    string? Os,
    string? AppVersion,
    string? Ip,
    string? UserAgent,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset? ExpiresAt,
    bool IsCurrent);

public sealed record RevokedCountResponse(int Revoked);

public sealed record SuccessResponse(bool Success);

public sealed record ClientResponse(
    string Id,
    string ClientId,
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt);

public sealed record ClientCreateRequest(
    string ClientId,
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool? IsEnabled);

public sealed record ClientUpdateRequest(
    string? ClientId,
    string? Name,
    IReadOnlyList<string>? RedirectUris,
    int? RequestsPerSecond,
    bool? IsEnabled);

public sealed record ClientSecretResponse(
    string Id,
    string ClientId,
    string ClientSecret);
