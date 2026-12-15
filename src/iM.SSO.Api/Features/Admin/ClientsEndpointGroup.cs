using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Common.Identity;
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using iM.SSO.Api.Common.Queryable;
using iM.SSO.Api.Common.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin;

public sealed class ClientsEndpointGroup : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/clients").WithTags("AdminClients");

        group.MapGet("/", ListAsync)
            .WithName("ListClients")
            .WithSummary("List application clients")
            .WithDescription("Returns every non-archived OAuth application client. Requires CanReadClients.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<ClientResponse[]>();

        group.MapPost("/pagination", PaginateAsync)
            .WithName("PaginateClients")
            .WithSummary("Paginate application clients")
            .WithDescription(
                "Server-side filter/sort/page over active application clients. Body is TableQueryRequest.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<TableQueryResponse<ClientResponse>>();

        group.MapPost("/pagination/archive", PaginateArchiveAsync)
            .WithName("PaginateArchivedClients")
            .WithSummary("Paginate archived application clients")
            .WithDescription("Same table query as PaginateClients but only soft-deleted clients.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<TableQueryResponse<ClientResponse>>();

        group.MapGet("/{id:guid}", GetByIdAsync)
            .WithName("GetClient")
            .WithSummary("Get application client by id")
            .WithDescription("Returns one active client. Never includes secret or hash. 404 if missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/archive/{id:guid}", GetArchiveByIdAsync)
            .WithName("GetArchivedClient")
            .WithSummary("Get archived application client by id")
            .WithDescription("Returns one soft-deleted client. 404 if not found in archive.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateAsync)
            .WithName("CreateClient")
            .WithSummary("Create application client")
            .WithDescription(
                "Registers a new OAuth application client and returns the plaintext client secret once. " +
                "Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .Produces<ClientSecretResponse>();

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateClient")
            .WithSummary("Update application client")
            .WithDescription("Updates client metadata. Does not rotate the secret. Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteClient")
            .WithSummary("Archive (soft-delete) application client")
            .WithDescription("Soft-deletes the client. Use RepairClient to restore. Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/repair/{id:guid}", RepairAsync)
            .WithName("RepairClient")
            .WithSummary("Restore archived application client")
            .WithDescription("Clears soft-delete on an archived client. Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .Produces<ClientResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/rotate-secret", RotateSecretAsync)
            .WithName("RotateClientSecret")
            .WithSummary("Rotate client secret")
            .WithDescription(
                "Generates a new client secret, replaces the stored hash, and returns the plaintext once. " +
                "Requires CanManageClients.")
            .RequireAuthorization(AuthorizationPolicies.CanManageClients)
            .Produces<ClientSecretResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> ListAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var clients = await db.ApplicationClients.AsNoTracking()
            .OrderBy(c => c.Name)
            .ThenBy(c => c.ClientId)
            .ToListAsync(cancellationToken);

        return Results.Ok(clients.Select(ToResponse).ToArray());
    }

    private static Task<IResult> PaginateAsync(
        [FromBody] TableQueryRequest body,
        AppDbContext db,
        CancellationToken cancellationToken) =>
        PaginateCoreAsync(body, db, archive: false, cancellationToken);

    private static Task<IResult> PaginateArchiveAsync(
        [FromBody] TableQueryRequest body,
        AppDbContext db,
        CancellationToken cancellationToken) =>
        PaginateCoreAsync(body, db, archive: true, cancellationToken);

    private static async Task<IResult> PaginateCoreAsync(
        TableQueryRequest body,
        AppDbContext db,
        bool archive,
        CancellationToken cancellationToken)
    {
        var request = body.ToQueryRequest();
        IQueryable<ApplicationClient> query = archive
            ? db.ApplicationClients.IgnoreQueryFilters().Where(c => c.IsDeleted)
            : db.ApplicationClients;

        query = query.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search;
            query = query.Where(c => c.ClientId.Contains(search) || c.Name.Contains(search));
        }

        var filtered = query.ApplyFilters(request).ApplySort(request);
        if (string.IsNullOrWhiteSpace(request.SortBy))
        {
            filtered = filtered.OrderBy(c => c.Name).ThenBy(c => c.ClientId);
        }

        var total = await filtered.CountAsync(cancellationToken);
        var items = await filtered
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Results.Ok(new TableQueryResponse<ClientResponse>
        {
            Count = total,
            Data = items.Select(ToResponse).ToArray(),
        });
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        return client is null ? Results.NotFound() : Results.Ok(ToResponse(client));
    }

    private static async Task<IResult> GetArchiveByIdAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted, cancellationToken);
        return client is null ? Results.NotFound() : Results.Ok(ToResponse(client));
    }

    private static async Task<IResult> CreateAsync(
        [FromBody] ClientCreateRequest request,
        AppDbContext db,
        IPasswordHasher<ApplicationClient> hasher,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizeClientId(request.ClientId, out var clientId, out var clientIdError))
        {
            return Results.BadRequest(new { error = clientIdError });
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Results.BadRequest(new { error = "Name is required." });
        }

        if (!TryNormalizeRedirectUris(request.RedirectUris, requireNonEmpty: true, out var redirectUris, out var uriError))
        {
            return Results.BadRequest(new { error = uriError });
        }

        if (!TryValidateRps(request.RequestsPerSecond, out var rpsError))
        {
            return Results.BadRequest(new { error = rpsError });
        }

        if (await db.ApplicationClients.IgnoreQueryFilters()
                .AnyAsync(c => c.ClientId == clientId, cancellationToken))
        {
            return Results.Conflict(new { error = "Client id already exists." });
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
        return Results.Ok(ToSecretResponse(client, secret));
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        [FromBody] ClientUpdateRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return Results.NotFound();
        }

        if (request.ClientId is not null)
        {
            if (!TryNormalizeClientId(request.ClientId, out var clientId, out var clientIdError))
            {
                return Results.BadRequest(new { error = clientIdError });
            }

            if (await db.ApplicationClients.IgnoreQueryFilters()
                    .AnyAsync(c => c.ClientId == clientId && c.Id != id, cancellationToken))
            {
                return Results.Conflict(new { error = "Client id already exists." });
            }

            client.ClientId = clientId;
        }

        if (request.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest(new { error = "Name cannot be empty." });
            }

            client.Name = request.Name.Trim();
        }

        if (request.RedirectUris is not null)
        {
            if (!TryNormalizeRedirectUris(request.RedirectUris, requireNonEmpty: true, out var redirectUris, out var uriError))
            {
                return Results.BadRequest(new { error = uriError });
            }

            client.RedirectUris = redirectUris;
        }

        if (request.RequestsPerSecond is int rps)
        {
            if (!TryValidateRps(rps, out var rpsError))
            {
                return Results.BadRequest(new { error = rpsError });
            }

            client.RequestsPerSecond = rps;
        }

        if (request.IsEnabled is bool isEnabled)
        {
            client.IsEnabled = isEnabled;
        }

        client.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(client));
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return Results.NotFound();
        }

        client.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(client));
    }

    private static async Task<IResult> RepairAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted, cancellationToken);
        if (client is null)
        {
            return Results.NotFound();
        }

        client.IsDeleted = false;
        client.DeletedAt = null;
        client.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(client));
    }

    private static async Task<IResult> RotateSecretAsync(
        Guid id,
        AppDbContext db,
        IPasswordHasher<ApplicationClient> hasher,
        CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return Results.NotFound();
        }

        var secret = ClientSecretGenerator.Create();
        client.ClientSecretHash = hasher.HashPassword(client, secret);
        client.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToSecretResponse(client, secret));
    }

    private static bool TryNormalizeClientId(string? raw, out string clientId, out string? error)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            clientId = string.Empty;
            error = "Client id is required.";
            return false;
        }

        clientId = raw.Trim().ToLowerInvariant();
        if (clientId.Length > 128)
        {
            error = "Client id must be at most 128 characters.";
            return false;
        }

        error = null;
        return true;
    }

    private static bool TryNormalizeRedirectUris(
        IReadOnlyList<string>? raw,
        bool requireNonEmpty,
        out List<string> uris,
        out string? error)
    {
        uris = [];
        if (raw is null || raw.Count == 0)
        {
            if (requireNonEmpty)
            {
                error = "At least one redirect URI is required.";
                return false;
            }

            error = null;
            return true;
        }

        var normalized = new List<string>(raw.Count);
        foreach (var entry in raw)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                error = "Redirect URIs cannot contain empty values.";
                return false;
            }

            var trimmed = entry.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            {
                error = $"Invalid redirect URI: {trimmed}";
                return false;
            }

            if (!string.IsNullOrEmpty(uri.Fragment))
            {
                error = $"Redirect URI must not contain a fragment: {trimmed}";
                return false;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                error = $"Redirect URI must be absolute http or https: {trimmed}";
                return false;
            }

            normalized.Add(trimmed);
        }

        if (normalized.Distinct(StringComparer.Ordinal).Count() != normalized.Count)
        {
            error = "Redirect URIs must be distinct.";
            return false;
        }

        uris = normalized;
        error = null;
        return true;
    }

    private static bool TryValidateRps(int rps, out string? error)
    {
        if (rps < 1)
        {
            error = "Requests per second must be at least 1.";
            return false;
        }

        error = null;
        return true;
    }

    private static ClientResponse ToResponse(ApplicationClient client) =>
        new(
            client.Id.ToString(),
            client.ClientId,
            client.Name,
            client.RedirectUris.ToArray(),
            client.RequestsPerSecond,
            client.IsEnabled,
            client.CreatedAt,
            client.UpdatedAt,
            client.DeletedAt);

    private static ClientSecretResponse ToSecretResponse(ApplicationClient client, string secret) =>
        new(client.Id.ToString(), client.ClientId, secret);
}