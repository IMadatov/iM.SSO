using iM.SSO.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins.UpdateAdmin;

public static class UpdateAdminEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}", HandleAsync)
            .WithName("UpdateAdmin")
            .WithSummary("Update operator")
            .WithDescription(
                "Updates display name, email, and roleIds. Does not change password (use SetAdminPassword) " +
                "or blocked flag (use SetAdminBlocked). 404 if missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] AdminUpdateRequest request,
        UpdateAdminHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(id, request, cancellationToken);
        return outcome.Status switch
        {
            UpdateAdminStatus.NotFound => Results.NotFound(),
            UpdateAdminStatus.DuplicateEmail => Results.Conflict(new { error = "Email already exists." }),
            UpdateAdminStatus.EmailRequired or UpdateAdminStatus.InvalidName or UpdateAdminStatus.MissingRoles
                => Results.BadRequest(new { error = outcome.Error }),
            _ => Results.Ok(outcome.Admin),
        };
    }
}