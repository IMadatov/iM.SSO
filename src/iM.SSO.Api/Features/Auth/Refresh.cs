using FluentValidation;
using iM.SSO.Infrastructure.Security;
using iM.SSO.Api.Infrastructure;

namespace iM.SSO.Api.Features.Auth;

public sealed record RefreshRequest(string RefreshToken);

public sealed class RefreshValidator : AbstractValidator<RefreshRequest>
{
}

public sealed class RefreshHandler(IOperatorTokenService tokens)
{
    public async Task<TokenResponse?> HandleAsync(RefreshRequest request, CancellationToken cancellationToken)
    {
        var pair = await tokens.RotateAsync(request.RefreshToken, cancellationToken);
        return pair is null ? null : AuthMappings.ToResponse(pair);
    }
}

public static class RefreshEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/refresh", HandleAsync)
            .WithName("Refresh")
            .WithSummary("Refresh access token")
            .WithDescription(
                "Exchanges a valid refresh token for a new access + refresh token pair. " +
                "401 if the refresh token is missing, expired, or revoked.")
            .AddEndpointFilter<ValidationEndpointFilter<RefreshRequest>>()
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        RefreshRequest request,
        RefreshHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(request, cancellationToken);
        return response is null ? Results.Unauthorized() : Results.Ok(response);
    }
}
