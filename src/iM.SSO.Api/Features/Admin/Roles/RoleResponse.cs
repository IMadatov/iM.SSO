namespace iM.SSO.Api.Features.Admin.Roles;

public sealed record RoleResponse(
    string Id,
    string Name,
    IReadOnlyList<string> Permissions,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt);
