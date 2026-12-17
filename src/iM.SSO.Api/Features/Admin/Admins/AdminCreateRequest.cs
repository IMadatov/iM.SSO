namespace iM.SSO.Api.Features.Admin.Admins;

public sealed record AdminCreateRequest(
    string Email,
    string Name,
    string Password,
    IReadOnlyList<string>? RoleIds);
