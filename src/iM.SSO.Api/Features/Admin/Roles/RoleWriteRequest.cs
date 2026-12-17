namespace iM.SSO.Api.Features.Admin.Roles;

public sealed record RoleWriteRequest(string Name, IReadOnlyList<string>? Permissions);
