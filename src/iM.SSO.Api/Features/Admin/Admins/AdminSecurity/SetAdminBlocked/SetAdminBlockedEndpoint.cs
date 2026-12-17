using iM.SSO.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminBlocked;

public static class SetAdminBlockedEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}/block", HandleAsync)
            .WithName("SetAdminBlocked")
            .WithSummary("Block or unblock operator")
            .WithDescription(
                "Sets isBlocked. Blocked operators cannot sign in; existing sessions should be revoked separately if needed.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] SetBlockedRequest request,
        SetAdminBlockedHandler handler,
        CancellationToken cancellationToken)
    {
        var admin = await handler.HandleAsync(id, request, cancellationToken);
        return admin is null ? Results.NotFound() : Results.Ok(admin);
    }
}