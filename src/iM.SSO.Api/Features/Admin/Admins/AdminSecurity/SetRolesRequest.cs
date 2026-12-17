namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity;

public sealed record SetRolesRequest(IReadOnlyList<string>? RoleIds);
