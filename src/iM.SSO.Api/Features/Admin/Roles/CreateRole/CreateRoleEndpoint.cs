using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Roles.CreateRole;

public static class CreateRoleEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/", HandleAsync)
            .WithName("CreateRole")
            .WithSummary("Create role")
            .WithDescription(
                "Creates a role with name, description, and permission key list. " +
                "Permission keys must exist in the catalog (ListPermissionCatalog). Requires CanWriteRoles.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .AddEndpointFilter<ValidationEndpointFilter<RoleWriteRequest>>()
            .Produces<RoleResponse>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] RoleWriteRequest request,
        CreateRoleHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(request, cancellationToken);
        return outcome.DuplicateName
            ? Results.Conflict(new { error = "Role name already exists." })
            : Results.Ok(outcome.Created);
    }
}
