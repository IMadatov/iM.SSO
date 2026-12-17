using iM.SSO.Api.Auth;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients;

public sealed record ClientUpdateRequest(
    string? Name,
    IReadOnlyList<string>? RedirectUris,
    int? RequestsPerSecond,
    bool? IsEnabled);

public enum UpdateClientStatus
{
    Ok,
    NotFound,
    Invalid,
}

public sealed record UpdateClientOutcome(ClientResponse? Client, UpdateClientStatus Status, string? Error);

public sealed class UpdateClientHandler(AppDbContext db)
{
    public async Task<UpdateClientOutcome> HandleAsync(
        Guid id,
        ClientUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return new UpdateClientOutcome(null, UpdateClientStatus.NotFound, null);
        }

        if (request.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return new UpdateClientOutcome(null, UpdateClientStatus.Invalid, "Name cannot be empty.");
            }

            client.Name = request.Name.Trim();
        }

        if (request.RedirectUris is not null)
        {
            if (!ClientMappings.TryNormalizeRedirectUris(
                    request.RedirectUris,
                    requireNonEmpty: true,
                    out var redirectUris,
                    out var uriError))
            {
                return new UpdateClientOutcome(null, UpdateClientStatus.Invalid, uriError);
            }

            client.RedirectUris = redirectUris;
        }

        if (request.RequestsPerSecond is { } rps)
        {
            if (!ClientMappings.TryValidateRps(rps, out var rpsError))
            {
                return new UpdateClientOutcome(null, UpdateClientStatus.Invalid, rpsError);
            }

            client.RequestsPerSecond = rps;
        }

        if (request.IsEnabled is { } isEnabled)
        {
            client.IsEnabled = isEnabled;
        }

        client.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return new UpdateClientOutcome(ClientMappings.ToResponse(client), UpdateClientStatus.Ok, null);
    }
}

public static class UpdateClientEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}", HandleAsync)
            .WithName("UpdateClient")
            .WithSummary("Update application client")
            .WithDescription("Updates client metadata. Does not rotate the secret. Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] ClientUpdateRequest request,
        UpdateClientHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(id, request, cancellationToken);
        return outcome.Status switch
        {
            UpdateClientStatus.NotFound => Results.NotFound(),
            UpdateClientStatus.Invalid => Results.BadRequest(new { error = outcome.Error }),
            _ => Results.Ok(outcome.Client),
        };
    }
}
