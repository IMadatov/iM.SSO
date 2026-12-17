using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.EndUsers.Register;

public static class RegisterEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/register", HandleAsync)
            .WithName("RegisterEndUser")
            .WithSummary("Register a department end-user")
            .WithDescription(
                "Creates an end-user account. Anonymous. Returns id, username, email, and display name. " +
                "Does not sign in or issue tokens. 400 if the payload is invalid. 409 if username or email is taken.")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationEndpointFilter<RegisterRequest>>()
            .Produces<RegisterResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] RegisterRequest request,
        RegisterHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(request, cancellationToken);
        return outcome.Conflict switch
        {
            RegisterConflict.UserName => Results.Conflict(new { error = "Username already exists.", field = "userName" }),
            RegisterConflict.Email => Results.Conflict(new { error = "Email already exists.", field = "email" }),
            _ => Results.Json(outcome.Created, statusCode: StatusCodes.Status201Created),
        };
    }
}
