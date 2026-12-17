using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminPassword;

public static class SetAdminPasswordEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}/password", HandleAsync)
            .WithName("SetAdminPassword")
            .WithSummary("Set operator password")
            .WithDescription(
                "Admin-set password reset (hashed). Returns SuccessResponse. Does not return the new password.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .AddEndpointFilter<ValidationEndpointFilter<SetPasswordRequest>>()
            .Produces<SuccessResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] SetPasswordRequest request,
        SetAdminPasswordHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(id, request, cancellationToken);
        return response is null ? Results.NotFound() : Results.Ok(response);
    }
}