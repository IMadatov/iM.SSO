using iM.SSO.Infrastructure.Persistence;

namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserMeResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);

public sealed class EndUserMeHandler(AppDbContext db)
{
    public async Task<EndUserMeResponse?> HandleAsync(string? sessionToken, CancellationToken cancellationToken)
    {
        var user = await EndUserSessionLookup.FindSignedInUserAsync(db, sessionToken, DateTimeOffset.UtcNow, cancellationToken);
        return user is null ? null : new EndUserMeResponse(user.Id, user.UserName, user.Email, user.DisplayName);
    }
}

public static class EndUserMeEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/me", HandleAsync)
            .WithName("GetCurrentEndUser")
            .WithSummary("Current end-user profile")
            .WithDescription(
                "Returns id, username, email, and display name of the end-user behind the imsso_session cookie. " +
                "The Auth app uses this instead of keeping user data in browser storage. Not cached (no-store). " +
                "401 if there is no cookie or the session is unknown, expired, revoked, or the user is inactive.")
            .AllowAnonymous()
            .Produces<EndUserMeResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        EndUserMeHandler handler,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        var me = await handler.HandleAsync(EndUserSessionCookie.Read(httpContext.Request), cancellationToken);
        return me is null
            ? Results.Json(new { error = "Not signed in." }, statusCode: StatusCodes.Status401Unauthorized)
            : Results.Ok(me);
    }
}
