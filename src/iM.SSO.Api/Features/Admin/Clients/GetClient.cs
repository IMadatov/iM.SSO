using iM.SSO.Api.Auth;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients;

public static class GetClientEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}", HandleAsync)
            .WithName("GetClient")
            .WithSummary("Get application client by id")
            .WithDescription("Returns one active client. Never includes secret or hash. 404 if missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        GetClientHandler handler,
        CancellationToken cancellationToken)
    {
        var client = await handler.HandleAsync(id, cancellationToken);
        return client is null ? Results.NotFound() : Results.Ok(client);
    }
}

public sealed class GetClientHandler(AppDbContext db)
{
    public async Task<ClientResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        return client is null ? null : ClientMappings.ToResponse(client);
    }
}
