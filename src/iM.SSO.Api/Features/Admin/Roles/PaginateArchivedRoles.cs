using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Roles;

public sealed class PaginateArchivedRolesHandler(AppDbContext db)
{
    public Task<TableQueryResponse<RoleResponse>> HandleAsync(
        TableQueryRequest body,
        CancellationToken cancellationToken) =>
        RoleMappings.PaginateAsync(body, db, archive: true, cancellationToken);
}

public static class PaginateArchivedRolesEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/pagination/archive", HandleAsync)
            .WithName("PaginateArchivedRoles")
            .WithSummary("Paginate archived roles")
            .WithDescription(
                "Same table query as PaginateRoles but only soft-deleted (archived) roles. " +
                "Use RepairRole to restore.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<TableQueryResponse<RoleResponse>>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] TableQueryRequest body,
        PaginateArchivedRolesHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(body, cancellationToken);
        return Results.Ok(response);
    }
}
