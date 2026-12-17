using FluentValidation;
using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients;

public sealed record ClientCreateRequest(
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool? IsEnabled);

public sealed class ClientCreateValidator : AbstractValidator<ClientCreateRequest>
{
    public ClientCreateValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                context.AddFailure(nameof(request.Name), "Name is required.");
                return;
            }

            if (!ClientMappings.TryNormalizeRedirectUris(
                    request.RedirectUris,
                    requireNonEmpty: true,
                    out _,
                    out var uriError))
            {
                context.AddFailure(nameof(request.RedirectUris), uriError);
                return;
            }

            if (!ClientMappings.TryValidateRps(request.RequestsPerSecond, out var rpsError))
            {
                context.AddFailure(nameof(request.RequestsPerSecond), rpsError);
            }
        });
    }
}

public enum CreateClientStatus
{
    Created,
    ClientIdAllocationFailed,
}

public sealed record CreateClientOutcome(ClientSecretResponse? Created, CreateClientStatus Status);

public sealed class CreateClientHandler(AppDbContext db, IPasswordHasher<ApplicationClient> hasher)
{
    public async Task<CreateClientOutcome> HandleAsync(
        ClientCreateRequest request,
        CancellationToken cancellationToken)
    {
        ClientMappings.TryNormalizeRedirectUris(
            request.RedirectUris,
            requireNonEmpty: true,
            out var redirectUris,
            out _);

        string? clientId = null;
        for (var attempt = 0; attempt < ClientIdGenerator.MaxCreateAttempts; attempt++)
        {
            var candidate = ClientIdGenerator.Create(request.Name);
            var taken = await db.ApplicationClients.IgnoreQueryFilters()
                .AnyAsync(c => c.ClientId == candidate, cancellationToken);
            if (!taken)
            {
                clientId = candidate;
                break;
            }
        }

        if (clientId is null)
        {
            return new CreateClientOutcome(null, CreateClientStatus.ClientIdAllocationFailed);
        }

        var secret = ClientSecretGenerator.Create();
        var now = DateTimeOffset.UtcNow;
        var client = new ApplicationClient
        {
            Id = Guid.NewGuid(),
            ClientId = clientId,
            Name = request.Name.Trim(),
            RedirectUris = redirectUris,
            RequestsPerSecond = request.RequestsPerSecond,
            IsEnabled = request.IsEnabled ?? true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        client.ClientSecretHash = hasher.HashPassword(client, secret);

        db.ApplicationClients.Add(client);
        await db.SaveChangesAsync(cancellationToken);
        return new CreateClientOutcome(ClientMappings.ToSecretResponse(client, secret), CreateClientStatus.Created);
    }
}

public static class CreateClientEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/", HandleAsync)
            .WithName("CreateClient")
            .WithSummary("Create application client")
            .WithDescription(
                "Registers a new OAuth application client. The server assigns clientId and returns it with the " +
                "plaintext client secret once. Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .AddEndpointFilter<ValidationEndpointFilter<ClientCreateRequest>>()
            .Produces<ClientSecretResponse>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] ClientCreateRequest request,
        CreateClientHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(request, cancellationToken);
        return outcome.Status == CreateClientStatus.ClientIdAllocationFailed
            ? Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Could not allocate a unique client id.")
            : Results.Ok(outcome.Created);
    }
}
