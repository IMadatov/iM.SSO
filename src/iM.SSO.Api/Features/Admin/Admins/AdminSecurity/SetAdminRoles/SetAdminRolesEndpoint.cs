using iM.SSO.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminRoles;

public static class SetAdminRolesEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}/role", HandleAsync)
            .WithName("SetAdminRoles")
            .WithSummary("Replace operator roles")
            .WithDescription(
                "Replaces the operator's roleIds entirely (multi-role). Body: { roleIds: guid[] }. " +
                "Effective permissions are the union of assigned roles (+ any user permissions).")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] SetRolesRequest request,
        SetAdminRolesHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(id, request, cancellationToken);
        return outcome.Status switch
        {
            SetAdminRolesStatus.NotFound => Results.NotFound(),
            SetAdminRolesStatus.MissingRoles => Results.BadRequest(new { error = "One or more roles were not found." }),
            _ => Results.Ok(outcome.Admin),
        };
    }
}