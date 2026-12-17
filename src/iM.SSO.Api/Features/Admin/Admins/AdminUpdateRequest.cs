namespace iM.SSO.Api.Features.Admin.Admins;

public sealed record AdminUpdateRequest(
    string? Email,
    string? Name,
    IReadOnlyList<string>? RoleIds);
