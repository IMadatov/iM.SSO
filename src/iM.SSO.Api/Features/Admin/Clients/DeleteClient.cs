using iM.SSO.Api.Auth;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients;

public static class DeleteClientEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}", HandleAsync)
            .WithName("DeleteClient")
            .WithSummary("Archive (soft-delete) application client")
            .WithDescription("Soft-deletes the client. Use RepairClient to restore. Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        DeleteClientHandler handler,
        CancellationToken cancellationToken)
    {
        var client = await handler.HandleAsync(id, cancellationToken);
        return client is null ? Results.NotFound() : Results.Ok(client);
    }
}

public sealed class DeleteClientHandler(AppDbContext db)
{
    public async Task<ClientResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return null;
        }

        client.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
        await db.SaveChangesAsync(cancellationToken);
        return ClientMappings.ToResponse(client);
    }
}
