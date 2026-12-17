using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients;

public static class ClientMappings
{
    public static ClientResponse ToResponse(ApplicationClient client) =>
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

    public static ClientSecretResponse ToSecretResponse(ApplicationClient client, string secret) =>
        new(client.Id.ToString(), client.ClientId, secret);

    public static bool TryNormalizeRedirectUris(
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

    public static bool TryValidateRps(int rps, out string? error)
    {
        if (rps < 1)
        {
            error = "Requests per second must be at least 1.";
            return false;
        }

        error = null;
        return true;
    }

    public static async Task<TableQueryResponse<ClientResponse>> PaginateAsync(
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

        return new TableQueryResponse<ClientResponse>
        {
            Count = total,
            Data = items.Select(ToResponse).ToArray(),
        };
    }
}
