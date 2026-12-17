using iM.SSO.Api.Auth;
using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Clients;

public static class PaginateClientsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/pagination", HandleAsync)
            .WithName("PaginateClients")
            .WithSummary("Paginate application clients")
            .WithDescription(
                "Server-side filter/sort/page over active application clients. Body is TableQueryRequest.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<TableQueryResponse<ClientResponse>>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] TableQueryRequest body,
        PaginateClientsHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(body, cancellationToken);
        return Results.Ok(response);
    }
}

public sealed class PaginateClientsHandler(AppDbContext db)
{
    public Task<TableQueryResponse<ClientResponse>> HandleAsync(
        TableQueryRequest body,
        CancellationToken cancellationToken) =>
        ClientMappings.PaginateAsync(body, db, archive: false, cancellationToken);
}
