using iM.SSO.Api.Auth;
using iM.SSO.Api.Common.Queryable;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Roles.PaginateRoles;

public static class PaginateRolesEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/pagination", HandleAsync)
            .WithName("PaginateRoles")
            .WithSummary("Paginate roles (table query)")
            .WithDescription(
                "Server-side filter/sort/page over active roles. Body is TableQueryRequest " +
                "(filters, multiSortMeta, first, rows). Returns TableQueryResponse of RoleResponse.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<TableQueryResponse<RoleResponse>>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] TableQueryRequest body,
        PaginateRolesHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(body, cancellationToken);
        return Results.Ok(response);
    }
}
