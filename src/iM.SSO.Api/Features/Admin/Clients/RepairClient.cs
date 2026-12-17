using iM.SSO.Api.Auth;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients;

public static class RepairClientEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/repair/{id:guid}", HandleAsync)
            .WithName("RepairClient")
            .WithSummary("Restore archived application client")
            .WithDescription("Clears soft-delete on an archived client. Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        RepairClientHandler handler,
        CancellationToken cancellationToken)
    {
        var client = await handler.HandleAsync(id, cancellationToken);
        return client is null ? Results.NotFound() : Results.Ok(client);
    }
}

public sealed class RepairClientHandler(AppDbContext db)
{
    public async Task<ClientResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted, cancellationToken);
        if (client is null)
        {
            return null;
        }

        client.IsDeleted = false;
        client.DeletedAt = null;
        client.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ClientMappings.ToResponse(client);
    }
}
