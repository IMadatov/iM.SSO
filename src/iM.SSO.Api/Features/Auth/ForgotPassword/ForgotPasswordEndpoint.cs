using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Auth.ForgotPassword;

public static class ForgotPasswordEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/forgot-password", HandleAsync)
            .WithName("ForgotPassword")
            .WithSummary("Request password reset email")
            .WithDescription(
                "Starts the forgot-password flow for the given email. Always returns 200 to avoid account enumeration. " +
                "Email delivery may be stubbed in development.")
            .AddEndpointFilter<ValidationEndpointFilter<ForgotPasswordRequest>>()
            .Produces(StatusCodes.Status200OK);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] ForgotPasswordRequest request,
        ForgotPasswordHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(request, cancellationToken);
        return Results.Ok();
    }
}
