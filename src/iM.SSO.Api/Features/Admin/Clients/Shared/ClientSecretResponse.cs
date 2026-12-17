namespace iM.SSO.Api.Features.Admin.Clients;

public sealed record ClientSecretResponse(
    string Id,
    string ClientId,
    string ClientSecret);
