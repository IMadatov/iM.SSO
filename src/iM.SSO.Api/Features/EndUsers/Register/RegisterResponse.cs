namespace iM.SSO.Api.Features.EndUsers.Register;

public sealed record RegisterResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);
