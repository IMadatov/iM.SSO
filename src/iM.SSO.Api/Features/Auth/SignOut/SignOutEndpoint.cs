namespace iM.SSO.Api.Features.Auth.SignOut;

public static class SignOutEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-out", HandleAsync)
            .WithName("SignOut")
            .WithSummary("Sign out and revoke refresh session")
            .WithDescription(
                "Revokes the current refresh session when a refresh token is supplied. " +
                "AllowAnonymous so clients can clear local state even without a valid access token.")
            .AllowAnonymous()
            .Produces<SignOutResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        HttpContext http,
        SignOutHandler handler,
        CancellationToken cancellationToken)
    {
        var header = http.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Unauthorized();
        }

        var accessToken = header["Bearer ".Length..].Trim();
        var revoked = await handler.HandleAsync(accessToken, cancellationToken);
        return revoked ? Results.Ok(new SignOutResponse(true)) : Results.Unauthorized();
    }
}
