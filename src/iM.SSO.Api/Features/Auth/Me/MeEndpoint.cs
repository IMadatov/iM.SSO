using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Auth.Me;

public static class MeEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/me", HandleAsync)
            .WithName("Me")
            .WithSummary("Current operator profile")
            .WithDescription(
                "Returns the authenticated operator: id, email, display name, role names, and effective permission keys " +
                "(union of role + user permissions). Requires Bearer access token.")
            .RequireAuthorization()
            .Produces<MeResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        CurrentUserAccessor currentUser,
        MeHandler handler,
        CancellationToken cancellationToken)
    {
        if (!currentUser.TryGetUserId(out var userId))
        {
            return Results.Unauthorized();
        }

        var response = await handler.HandleAsync(userId, cancellationToken);
        return response is null ? Results.Unauthorized() : Results.Ok(response);
    }
}
