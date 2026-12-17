using iM.SSO.Api.Infrastructure;

namespace iM.SSO.Api.Features.Auth.SignInWithToken;

public static class SignInWithTokenEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-in-with-token", HandleAsync)
            .WithName("SignInWithToken")
            .WithSummary("Sign in with one-time / invite token")
            .WithDescription(
                "Completes sign-in using a short-lived invite or magic token. Returns access + refresh tokens. " +
                "401 if the token is invalid or spent.")
            .AddEndpointFilter<ValidationEndpointFilter<SignInWithTokenRequest>>()
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        SignInWithTokenRequest request,
        SignInWithTokenHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(request, cancellationToken);
        return response is null ? Results.Unauthorized() : Results.Ok(response);
    }
}
