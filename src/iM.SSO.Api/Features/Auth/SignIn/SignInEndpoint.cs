using iM.SSO.Api.Infrastructure;

namespace iM.SSO.Api.Features.Auth.SignIn;

public static class SignInEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-in", HandleAsync)
            .WithName("SignIn")
            .WithSummary("Operator email/password sign-in")
            .WithDescription(
                "Authenticates an operator with email and password. Returns access + refresh tokens only. " +
                "Call Me for profile, roles, and permissions. 401 if credentials are invalid or the user is blocked.")
            .AddEndpointFilter<ValidationEndpointFilter<SignInRequest>>()
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        SignInRequest request,
        SignInHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(request, cancellationToken);
        return response is null ? Results.Unauthorized() : Results.Ok(response);
    }
}
