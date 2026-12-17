using iM.SSO.Api.Auth;
using iM.SSO.Api.Common.Queryable;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins.PaginateAdmins;

public static class PaginateAdminsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/pagination", HandleAsync)
            .WithName("PaginateAdmins")
            .WithSummary("Paginate operators (table query)")
            .WithDescription(
                "Server-side filter/sort/page over active operators. Body is TableQueryRequest. " +
                "Returns TableQueryResponse of AdminResponse (includes roleIds).")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<TableQueryResponse<AdminResponse>>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] TableQueryRequest body,
        PaginateAdminsHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(body, cancellationToken);
        return Results.Ok(response);
    }
}