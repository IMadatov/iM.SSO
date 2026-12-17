namespace iM.SSO.Api.Features.Admin.Clients;

public sealed record ClientResponse(
    string Id,
    string ClientId,
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt);
