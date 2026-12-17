namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserRegisterRequest(
    string? UserName,
    string? Email,
    string? Password,
    string? DisplayName);

public sealed record EndUserRegisterResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);