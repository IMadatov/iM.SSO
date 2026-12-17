using iM.SSO.Api.Auth;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients;

public static class RotateClientSecretEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/rotate-secret", HandleAsync)
            .WithName("RotateClientSecret")
            .WithSummary("Rotate client secret")
            .WithDescription(
                "Generates a new client secret, replaces the stored hash, and returns the plaintext once. " +
                "Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .Produces<ClientSecretResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        RotateClientSecretHandler handler,
        CancellationToken cancellationToken)
    {
        var rotated = await handler.HandleAsync(id, cancellationToken);
        return rotated is null ? Results.NotFound() : Results.Ok(rotated);
    }
}

public sealed class RotateClientSecretHandler(AppDbContext db, IPasswordHasher<ApplicationClient> hasher)
{
    public async Task<ClientSecretResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return null;
        }

        var secret = ClientSecretGenerator.Create();
        client.ClientSecretHash = hasher.HashPassword(client, secret);
        client.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ClientMappings.ToSecretResponse(client, secret);
    }
}
