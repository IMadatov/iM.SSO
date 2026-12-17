namespace iM.SSO.Api.Features.EndUsers.Register;

public sealed record RegisterRequest(
    string? UserName,
    string? Email,
    string? Password,
    string? DisplayName);
