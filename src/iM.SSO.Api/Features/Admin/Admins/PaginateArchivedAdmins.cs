using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class PaginateArchivedAdminsHandler(AppDbContext db)
{
    public Task<TableQueryResponse<AdminResponse>> HandleAsync(
        TableQueryRequest body,
        CancellationToken cancellationToken) =>
        AdminMappings.PaginateAsync(body, db, archive: true, cancellationToken);
}

public static class PaginateArchivedAdminsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/pagination/archive", HandleAsync)
            .WithName("PaginateArchivedAdmins")
            .WithSummary("Paginate archived operators")
            .WithDescription(
                "Same table query as PaginateAdmins but only soft-deleted operators. Use RepairAdmin to restore.")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<TableQueryResponse<AdminResponse>>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] TableQueryRequest body,
        PaginateArchivedAdminsHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(body, cancellationToken);
        return Results.Ok(response);
    }
}
