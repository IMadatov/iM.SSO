namespace iM.SSO.Api.Features.Auth.Me;

public sealed record MeResponse(string Id, string Email, string Name, IReadOnlyList<string> Permissions);
