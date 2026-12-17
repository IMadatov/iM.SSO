# Admin Clients Slice Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Convert Admin clients from `ClientsEndpointGroup` to the dotnet-claude-kit Vertical Slice layout under `Features/Admin/Clients/`, while keeping `/api/admin/clients*` on the current HTTP and OpenAPI contract.

**Architecture:** `ClientsEndpoints` maps `/api/admin/clients`. Each use case is one file with endpoint + handler and that operation’s types. Shared mappings and responses live in `Clients/Shared/`. Create runs `ValidationEndpointFilter<ClientCreateRequest>`. Update stays 404-first in the handler. Raw handlers; no MediatR. Client DTO CLR names stay unchanged.

**Layout change:** After Tasks 1–3 produced folder-per-use-case files, the user chose the one-file VSA skill layout. Implementation now follows `docs/superpowers/specs/2026-12-17-admin-clients-slice-design.md`. The task steps below are the original folder layout and are superseded by that spec.

**Tech Stack:** .NET 10, Minimal APIs, EF Core, FluentValidation, xUnit + `AuthWebApplicationFactory`

**Spec:** `docs/superpowers/specs/2026-12-17-admin-clients-slice-design.md`

## Global Constraints

- Keep routes, OpenAPI names, tag `AdminClients`, policies `CanReadClients` / `CanManageClients`
- Keep `400` `{ "error": "Name is required." }`, `"At least one redirect URI is required."`, `"Redirect URIs cannot contain empty values."`, `"Invalid redirect URI: {trimmed}"`, `"Redirect URI must not contain a fragment: {trimmed}"`, `"Redirect URI must be absolute http or https: {trimmed}"`, `"Redirect URIs must be distinct."`, `"Requests per second must be at least 1."`, `"Name cannot be empty."`
- Keep Create `500` ProblemDetails title `"Could not allocate a unique client id."`
- Keep bare `404`
- Keep OpenAPI schema names `ClientResponse`, `ClientCreateRequest`, `ClientUpdateRequest`, `ClientSecretResponse`
- Create still returns `200`
- Do not add a validation filter on Update
- Do not double-map routes: `ClientsEndpoints` implements `IEndpointGroup` only after `ClientsEndpointGroup` is deleted
- Commit only if the user asks
- After code changes, run `graphify update .`
- Before exploring code, run `graphify query` when `graphify-out/graph.json` exists

## File structure

| Path | Role |
|------|------|
| `src/iM.SSO.Api/Features/Admin/Clients/ClientsEndpoints.cs` | `IEndpointGroup` mapper |
| `src/iM.SSO.Api/Features/Admin/Clients/ClientMappings.cs` | Response mapping, URI/RPS helpers, pagination |
| `src/iM.SSO.Api/Features/Admin/Clients/ClientResponse.cs` | Shared response DTO |
| `src/iM.SSO.Api/Features/Admin/Clients/ClientSecretResponse.cs` | Shared secret response DTO |
| `src/iM.SSO.Api/Features/Admin/Clients/CreateClient/*` | Create endpoint, handler, request, validator |
| `src/iM.SSO.Api/Features/Admin/Clients/UpdateClient/*` | Update endpoint, handler, request |
| `src/iM.SSO.Api/Features/Admin/Clients/{UseCase}/*` | Remaining Endpoint + Handler slices |
| `src/iM.SSO.Api/Features/Admin/AdminDtos.cs` | Keep `RoleSummary` only |
| `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs` | Register 10 Clients handlers |
| `tests/iM.SSO.Api.Tests/ClientsEndpointsTests.cs` | Extended contract assertions |
| `README.md` | Clients slice note |
| Delete `ClientsEndpointGroup.cs` | Old group |

---

### Task 1: Extend Clients contract tests and baseline

**Files:**
- Modify: `tests/iM.SSO.Api.Tests/ClientsEndpointsTests.cs`

**Interfaces:**
- Consumes: current `/api/admin/clients*` behavior
- Produces: contract assertions that later tasks must keep green

- [ ] **Step 1: Add the missing assertions to `ClientsEndpointsTests`**

Keep every existing test. Add this fact to the same class, reusing `CreateAuthedClientAsync`:

```csharp
[Fact]
public async Task Clients_contract_errors_and_missing_ids()
{
    var client = await CreateAuthedClientAsync();

    var blankName = await client.PostAsJsonAsync("/api/admin/clients", new
    {
        name = "  ",
        redirectUris = new[] { "https://example.com/callback" },
        requestsPerSecond = 10,
    });
    Assert.Equal(HttpStatusCode.BadRequest, blankName.StatusCode);
    using var blankDoc = await JsonDocument.ParseAsync(await blankName.Content.ReadAsStreamAsync());
    Assert.Equal("Name is required.", blankDoc.RootElement.GetProperty("error").GetString());

    var emptyRedirects = await client.PostAsJsonAsync("/api/admin/clients", new
    {
        name = "Bad",
        redirectUris = Array.Empty<string>(),
        requestsPerSecond = 10,
    });
    Assert.Equal(HttpStatusCode.BadRequest, emptyRedirects.StatusCode);
    using var emptyDoc = await JsonDocument.ParseAsync(await emptyRedirects.Content.ReadAsStreamAsync());
    Assert.Equal("At least one redirect URI is required.", emptyDoc.RootElement.GetProperty("error").GetString());

    var zeroRps = await client.PostAsJsonAsync("/api/admin/clients", new
    {
        name = "Bad",
        redirectUris = new[] { "https://example.com/callback" },
        requestsPerSecond = 0,
    });
    Assert.Equal(HttpStatusCode.BadRequest, zeroRps.StatusCode);
    using var rpsDoc = await JsonDocument.ParseAsync(await zeroRps.Content.ReadAsStreamAsync());
    Assert.Equal("Requests per second must be at least 1.", rpsDoc.RootElement.GetProperty("error").GetString());

    var missingId = Guid.NewGuid();
    var missingGet = await client.GetAsync($"/api/admin/clients/{missingId}");
    Assert.Equal(HttpStatusCode.NotFound, missingGet.StatusCode);

    var missingUpdate = await client.PutAsJsonAsync($"/api/admin/clients/{missingId}", new { name = "Nope" });
    Assert.Equal(HttpStatusCode.NotFound, missingUpdate.StatusCode);

    var missingRotate = await client.PostAsync($"/api/admin/clients/{missingId}/rotate-secret", null);
    Assert.Equal(HttpStatusCode.NotFound, missingRotate.StatusCode);
}
```

In the existing `Clients_validation_returns_400` fact, after each 400 assertion, parse the body and check the current error string:

```csharp
using var emptyDoc = await JsonDocument.ParseAsync(await emptyRedirects.Content.ReadAsStreamAsync());
Assert.Equal("At least one redirect URI is required.", emptyDoc.RootElement.GetProperty("error").GetString());

using var fragmentDoc = await JsonDocument.ParseAsync(await fragmentUri.Content.ReadAsStreamAsync());
Assert.Equal(
    "Redirect URI must not contain a fragment: https://example.com/cb#frag",
    fragmentDoc.RootElement.GetProperty("error").GetString());

using var rpsDoc = await JsonDocument.ParseAsync(await zeroRps.Content.ReadAsStreamAsync());
Assert.Equal("Requests per second must be at least 1.", rpsDoc.RootElement.GetProperty("error").GetString());
```

- [ ] **Step 2: Run the Clients tests against current code**

Run: `dotnet test iM.SSO.slnx --nologo --filter FullyQualifiedName~ClientsEndpointsTests`

Expected: PASS. These assertions describe current behavior.

---

### Task 2: Move Client DTOs and add mappings/validator

**Files:**
- Create: `src/iM.SSO.Api/Features/Admin/Clients/ClientResponse.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Clients/ClientSecretResponse.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Clients/CreateClient/ClientCreateRequest.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Clients/CreateClient/ClientCreateValidator.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Clients/UpdateClient/ClientUpdateRequest.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Clients/ClientMappings.cs`
- Modify: `src/iM.SSO.Api/Features/Admin/AdminDtos.cs`
- Modify: `src/iM.SSO.Api/Features/Admin/ClientsEndpointGroup.cs`

Do not create `ClientsEndpoints` as `IEndpointGroup` in this task. Do not delete `ClientsEndpointGroup.cs`. Duplicate CLR type names in the same assembly would change OpenAPI schema names, so move the records; do not copy them.

**Interfaces:**
- Consumes: current Client DTO shapes in `AdminDtos.cs` and helpers in `ClientsEndpointGroup`
- Produces:
  - `ClientResponse`, `ClientSecretResponse` in namespace `iM.SSO.Api.Features.Admin.Clients`
  - `ClientCreateRequest` in namespace `iM.SSO.Api.Features.Admin.Clients.CreateClient`
  - `ClientUpdateRequest` in namespace `iM.SSO.Api.Features.Admin.Clients.UpdateClient`
  - `ClientCreateValidator : AbstractValidator<ClientCreateRequest>`
  - `ClientMappings.ToResponse`, `ToSecretResponse`, `TryNormalizeRedirectUris`, `TryValidateRps`, `PaginateAsync`

- [ ] **Step 1: Move the four DTO records without renaming them**

`ClientResponse.cs`:

```csharp
namespace iM.SSO.Api.Features.Admin.Clients;

public sealed record ClientResponse(
    string Id,
    string ClientId,
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt);
```

`ClientSecretResponse.cs`:

```csharp
namespace iM.SSO.Api.Features.Admin.Clients;

public sealed record ClientSecretResponse(
    string Id,
    string ClientId,
    string ClientSecret);
```

`CreateClient/ClientCreateRequest.cs`:

```csharp
namespace iM.SSO.Api.Features.Admin.Clients.CreateClient;

public sealed record ClientCreateRequest(
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool? IsEnabled);
```

`UpdateClient/ClientUpdateRequest.cs`:

```csharp
namespace iM.SSO.Api.Features.Admin.Clients.UpdateClient;

public sealed record ClientUpdateRequest(
    string? Name,
    IReadOnlyList<string>? RedirectUris,
    int? RequestsPerSecond,
    bool? IsEnabled);
```

`AdminDtos.cs` becomes:

```csharp
namespace iM.SSO.Api.Features.Admin;

public sealed record RoleSummary(string Id, string Name);
```

- [ ] **Step 2: Keep `ClientsEndpointGroup` compiling against the moved types**

Add these usings to `ClientsEndpointGroup.cs`:

```csharp
using iM.SSO.Api.Features.Admin.Clients;
using iM.SSO.Api.Features.Admin.Clients.CreateClient;
using iM.SSO.Api.Features.Admin.Clients.UpdateClient;
```

The old group still maps the current routes until Task 4.

- [ ] **Step 3: Add `ClientMappings`**

```csharp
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
```

Optionally switch `ClientsEndpointGroup` helpers to call `ClientMappings`. Either way, behavior must stay identical.

- [ ] **Step 4: Add `ClientCreateValidator`**

```csharp
using FluentValidation;

namespace iM.SSO.Api.Features.Admin.Clients.CreateClient;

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
```

The old create handler still validates inline until Task 4. The validator is unused until `CreateClientEndpoint` attaches the filter and the new mapper is live.

- [ ] **Step 5: Run Clients tests**

Run: `dotnet test iM.SSO.slnx --nologo --filter FullyQualifiedName~ClientsEndpointsTests`

Expected: PASS

---

### Task 3: Add Clients slices

**Files:**
- Create the ten use-case folders from the spec
- Create: `src/iM.SSO.Api/Features/Admin/Clients/ClientsEndpoints.cs`

Do not implement `IEndpointGroup` on `ClientsEndpoints` yet. `MapEndpointGroups` discovers every `IEndpointGroup`. Adding the interface while `ClientsEndpointGroup` still exists would double-map `/api/admin/clients`.

**Interfaces:**
- Consumes: `ClientMappings`, moved DTOs, `ClientCreateValidator`
- Produces: ten `Map(RouteGroupBuilder)` methods and handlers listed below. `ClientsEndpoints.Map` exists but is not discovered until Task 4.

Copy `WithName`, summary, description, policy, and `Produces` verbatim from `ClientsEndpointGroup.Map`. Handlers never return `IResult`.

- [ ] **Step 1: Add list, paginate, get, delete, and repair slices**

`ListClients/ListClientsHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients.ListClients;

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
```

`ListClients/ListClientsEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Clients.ListClients;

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
```

`PaginateClients/PaginateClientsHandler.cs`:

```csharp
using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;

namespace iM.SSO.Api.Features.Admin.Clients.PaginateClients;

public sealed class PaginateClientsHandler(AppDbContext db)
{
    public Task<TableQueryResponse<ClientResponse>> HandleAsync(
        TableQueryRequest body,
        CancellationToken cancellationToken) =>
        ClientMappings.PaginateAsync(body, db, archive: false, cancellationToken);
}
```

`PaginateClients/PaginateClientsEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;
using iM.SSO.Api.Common.Queryable;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Clients.PaginateClients;

public static class PaginateClientsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/pagination", HandleAsync)
            .WithName("PaginateClients")
            .WithSummary("Paginate application clients")
            .WithDescription(
                "Server-side filter/sort/page over active application clients. Body is TableQueryRequest.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<TableQueryResponse<ClientResponse>>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] TableQueryRequest body,
        PaginateClientsHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(body, cancellationToken);
        return Results.Ok(response);
    }
}
```

`PaginateArchivedClients/PaginateArchivedClientsHandler.cs`:

```csharp
using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;

namespace iM.SSO.Api.Features.Admin.Clients.PaginateArchivedClients;

public sealed class PaginateArchivedClientsHandler(AppDbContext db)
{
    public Task<TableQueryResponse<ClientResponse>> HandleAsync(
        TableQueryRequest body,
        CancellationToken cancellationToken) =>
        ClientMappings.PaginateAsync(body, db, archive: true, cancellationToken);
}
```

`PaginateArchivedClients/PaginateArchivedClientsEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;
using iM.SSO.Api.Common.Queryable;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Clients.PaginateArchivedClients;

public static class PaginateArchivedClientsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/pagination/archive", HandleAsync)
            .WithName("PaginateArchivedClients")
            .WithSummary("Paginate archived application clients")
            .WithDescription("Same table query as PaginateClients but only soft-deleted clients.")
            .RequireAuthorization(AuthorizationPolicies.CanReadClients)
            .Produces<TableQueryResponse<ClientResponse>>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] TableQueryRequest body,
        PaginateArchivedClientsHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(body, cancellationToken);
        return Results.Ok(response);
    }
}
```

`GetClient/GetClientHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients.GetClient;

public sealed class GetClientHandler(AppDbContext db)
{
    public async Task<ClientResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        return client is null ? null : ClientMappings.ToResponse(client);
    }
}
```

`GetClient/GetClientEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Clients.GetClient;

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
```

`GetArchivedClient/GetArchivedClientHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients.GetArchivedClient;

public sealed class GetArchivedClientHandler(AppDbContext db)
{
    public async Task<ClientResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var client = await db.ApplicationClients.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted, cancellationToken);
        return client is null ? null : ClientMappings.ToResponse(client);
    }
}
```

`GetArchivedClient/GetArchivedClientEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Clients.GetArchivedClient;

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
```

`DeleteClient/DeleteClientHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients.DeleteClient;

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
```

`DeleteClient/DeleteClientEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Clients.DeleteClient;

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
```

`RepairClient/RepairClientHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients.RepairClient;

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
```

`RepairClient/RepairClientEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Clients.RepairClient;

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
```

- [ ] **Step 2: Add Create, Update, and Rotate slices**

Create outcome:

```csharp
public enum CreateClientStatus { Created, ClientIdAllocationFailed }

public sealed record CreateClientOutcome(ClientSecretResponse? Created, CreateClientStatus Status);
```

`CreateClient/CreateClientHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients.CreateClient;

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
```

`CreateClient/CreateClientEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Clients.CreateClient;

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
```

`UpdateClient/UpdateClientHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients.UpdateClient;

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
```

`UpdateClient/UpdateClientEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Clients.UpdateClient;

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
```

`RotateClientSecret/RotateClientSecretHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Clients.RotateClientSecret;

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
```

`RotateClientSecret/RotateClientSecretEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Clients.RotateClientSecret;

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
```

- [ ] **Step 3: Add `ClientsEndpoints` without `IEndpointGroup`**

```csharp
using iM.SSO.Api.Features.Admin.Clients.CreateClient;
using iM.SSO.Api.Features.Admin.Clients.DeleteClient;
using iM.SSO.Api.Features.Admin.Clients.GetArchivedClient;
using iM.SSO.Api.Features.Admin.Clients.GetClient;
using iM.SSO.Api.Features.Admin.Clients.ListClients;
using iM.SSO.Api.Features.Admin.Clients.PaginateArchivedClients;
using iM.SSO.Api.Features.Admin.Clients.PaginateClients;
using iM.SSO.Api.Features.Admin.Clients.RepairClient;
using iM.SSO.Api.Features.Admin.Clients.RotateClientSecret;
using iM.SSO.Api.Features.Admin.Clients.UpdateClient;

namespace iM.SSO.Api.Features.Admin.Clients;

public sealed class ClientsEndpoints
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/clients").WithTags("AdminClients");
        ListClientsEndpoint.Map(group);
        PaginateClientsEndpoint.Map(group);
        PaginateArchivedClientsEndpoint.Map(group);
        GetClientEndpoint.Map(group);
        GetArchivedClientEndpoint.Map(group);
        CreateClientEndpoint.Map(group);
        UpdateClientEndpoint.Map(group);
        DeleteClientEndpoint.Map(group);
        RepairClientEndpoint.Map(group);
        RotateClientSecretEndpoint.Map(group);
    }
}
```

- [ ] **Step 4: Build**

Run: `dotnet build iM.SSO.slnx --nologo`

Expected: success. Clients tests still hit `ClientsEndpointGroup`.

---

### Task 4: Register handlers, cut over the mapper, remove the old group

**Files:**
- Modify: `src/iM.SSO.Api/Features/Admin/Clients/ClientsEndpoints.cs`
- Modify: `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs`
- Delete: `src/iM.SSO.Api/Features/Admin/ClientsEndpointGroup.cs`

**Interfaces:**
- Consumes: Task 3 slices and handlers
- Produces: live `ClientsEndpoints : IEndpointGroup` and scoped handler registrations

Do not leave `ClientsEndpointGroup` in the assembly after `ClientsEndpoints` implements `IEndpointGroup`.

- [ ] **Step 1: Register the ten handlers in `AddApiFeatures`**

Add these usings:

```csharp
using iM.SSO.Api.Features.Admin.Clients.CreateClient;
using iM.SSO.Api.Features.Admin.Clients.DeleteClient;
using iM.SSO.Api.Features.Admin.Clients.GetArchivedClient;
using iM.SSO.Api.Features.Admin.Clients.GetClient;
using iM.SSO.Api.Features.Admin.Clients.ListClients;
using iM.SSO.Api.Features.Admin.Clients.PaginateArchivedClients;
using iM.SSO.Api.Features.Admin.Clients.PaginateClients;
using iM.SSO.Api.Features.Admin.Clients.RepairClient;
using iM.SSO.Api.Features.Admin.Clients.RotateClientSecret;
using iM.SSO.Api.Features.Admin.Clients.UpdateClient;
```

Add these registrations:

```csharp
services.AddScoped<ListClientsHandler>();
services.AddScoped<PaginateClientsHandler>();
services.AddScoped<PaginateArchivedClientsHandler>();
services.AddScoped<GetClientHandler>();
services.AddScoped<GetArchivedClientHandler>();
services.AddScoped<CreateClientHandler>();
services.AddScoped<UpdateClientHandler>();
services.AddScoped<DeleteClientHandler>();
services.AddScoped<RepairClientHandler>();
services.AddScoped<RotateClientSecretHandler>();
```

- [ ] **Step 2: Make `ClientsEndpoints` an `IEndpointGroup` and delete the old group**

Add `using iM.SSO.Api.Common.Extensions;` and change the class to:

```csharp
public sealed class ClientsEndpoints : IEndpointGroup
```

Delete `src/iM.SSO.Api/Features/Admin/ClientsEndpointGroup.cs`.

- [ ] **Step 3: Run Clients tests**

Run: `dotnet test iM.SSO.slnx --nologo --filter FullyQualifiedName~ClientsEndpointsTests`

Expected: PASS

---

### Task 5: README and full verification

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Update README**

Change the solution-layout note to:

`Auth, EndUsers, Roles, Admins, and Clients use Endpoint → Handler slices.`

- [ ] **Step 2: Run the full suite**

Run: `dotnet test iM.SSO.slnx --nologo`

Expected: PASS

If OpenAPI export rewrites `src/iM.SSO.Web/openapi/openapi.json` with only reordering and unchanged schema names / Clients paths, restore that file with `git checkout -- src/iM.SSO.Web/openapi/openapi.json`.

- [ ] **Step 3: Update graphify**

Run: `graphify update .`
