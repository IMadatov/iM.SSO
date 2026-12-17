namespace iM.SSO.Api.Features.Admin.Admins.AdminSessions;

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
