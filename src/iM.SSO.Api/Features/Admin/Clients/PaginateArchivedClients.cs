using iM.SSO.Api.Auth;
using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Clients;

public static class PaginateArchivedClientsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/pagination/archive", HandleAsync)
            .WithName("PaginateArchivedClients")
            .WithSummary("Paginate archived application clients")
            .WithDescription("Same table query as PaginateClients but only soft-deleted clients.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<TableQueryResponse<ClientResponse>>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] TableQueryRequest body,
        PaginateArchivedClientsHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(body, cancellationToken);
        return Results.Ok(response);
    }
}

public sealed class PaginateArchivedClientsHandler(AppDbContext db)
{
    public Task<TableQueryResponse<ClientResponse>> HandleAsync(
        TableQueryRequest body,
        CancellationToken cancellationToken) =>
        ClientMappings.PaginateAsync(body, db, archive: true, cancellationToken);
}
