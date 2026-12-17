using FluentValidation;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Auth;

public sealed record ResetPasswordRequest(string Token, string Password);

public sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordRequest>
{
}

public sealed class ResetPasswordHandler
{
    public Task HandleAsync(ResetPasswordRequest request, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

public static class ResetPasswordEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/reset-password", HandleAsync)
            .WithName("ResetPassword")
            .WithSummary("Reset password with token")
            .WithDescription(
                "Completes password reset using a reset token and new password. " +
                "Currently returns 501 Not Implemented until the email reset pipeline is wired.")
            .AddEndpointFilter<ValidationEndpointFilter<ResetPasswordRequest>>()
            .Produces(StatusCodes.Status501NotImplemented);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] ResetPasswordRequest request,
        ResetPasswordHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(request, cancellationToken);
        return Results.StatusCode(StatusCodes.Status501NotImplemented);
    }
}
