using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Roles.UpdateRole;

public static class UpdateRoleEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}", HandleAsync)
            .WithName("UpdateRole")
            .WithSummary("Update role")
            .WithDescription(
                "Updates name, description, and replaces the role permission set. " +
                "404 if the role is missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .AddEndpointFilter<ValidationEndpointFilter<RoleWriteRequest>>()
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] RoleWriteRequest request,
        UpdateRoleHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(id, request, cancellationToken);
        return outcome.Status switch
        {
            UpdateRoleStatus.NotFound => Results.NotFound(),
            UpdateRoleStatus.DuplicateName => Results.Conflict(new { error = "Role name already exists." }),
            _ => Results.Ok(outcome.Role),
        };
    }
}
