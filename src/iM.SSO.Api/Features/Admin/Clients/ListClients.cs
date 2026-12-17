using iM.SSO.Api.Auth;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients;

public static class ListClientsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", HandleAsync)
            .WithName("ListClients")
            .WithSummary("List application clients")
            .WithDescription("Returns every non-archived OAuth application client. Requires CanReadClients.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<ClientResponse[]>();
    }

    private static async Task<IResult> HandleAsync(
        ListClientsHandler handler,
        CancellationToken cancellationToken)
    {
        var clients = await handler.HandleAsync(cancellationToken);
        return Results.Ok(clients);
    }
}

public sealed class ListClientsHandler(AppDbContext db)
{
    public async Task<ClientResponse[]> HandleAsync(CancellationToken cancellationToken)
    {
        var clients = await db.ApplicationClients.AsNoTracking()
            .OrderBy(c => c.Name)
            .ThenBy(c => c.ClientId)
            .ToListAsync(cancellationToken);
        return clients.Select(ClientMappings.ToResponse).ToArray();
    }
}
