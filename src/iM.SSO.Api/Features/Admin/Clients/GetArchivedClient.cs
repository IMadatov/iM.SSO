using iM.SSO.Api.Auth;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients;

public static class GetArchivedClientEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/archive/{id:guid}", HandleAsync)
            .WithName("GetArchivedClient")
            .WithSummary("Get archived application client by id")
            .WithDescription("Returns one soft-deleted client. 404 if not found in archive.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        GetArchivedClientHandler handler,
        CancellationToken cancellationToken)
    {
        var client = await handler.HandleAsync(id, cancellationToken);
        return client is null ? Results.NotFound() : Results.Ok(client);
    }
}

public sealed class GetArchivedClientHandler(AppDbContext db)
{
    public async Task<ClientResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted, cancellationToken);
        return client is null ? null : ClientMappings.ToResponse(client);
    }
}
