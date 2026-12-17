# Admin clients slice conversion — Design

**Date:** 2026-12-17  
**Status:** approved  
**Approach:** Convert Admin clients from `ClientsEndpointGroup` to the dotnet-claude-kit Vertical Slice layout: one file per use case under `Features/Admin/Clients/`, shared types in `Clients/Shared/`, raw handlers, no MediatR. Keep the current `/api/admin/clients*` HTTP contract, including error strings, the Create `500` ProblemDetails title, and OpenAPI schema names.

## Intent

Clients is the last Admin endpoint group: CRUD + archive plus rotate-secret. This pass converts it to the one-file Vertical Slice layout so an agent can open one use-case file and see the whole operation. Existing routes, status codes, JSON bodies, OpenAPI operation names, tag `AdminClients`, and schema names stay the contract.

## Goals

- Replace `ClientsEndpointGroup` with `ClientsEndpoints` implementing `IEndpointGroup`
- Put each Clients use case in one file: endpoint, handler, and that operation’s request/validator
- Keep shared `ClientResponse`, `ClientSecretResponse`, and mappings in `Clients/Shared/`
- Use one namespace for the Clients feature: `iM.SSO.Api.Features.Admin.Clients`
- Attach `ValidationEndpointFilter<ClientCreateRequest>` on Create only
- Keep Update 404-first in the handler, with no validation filter
- Keep current 200 / 400 / 404 JSON, including error strings
- Keep the current Create `500` ProblemDetails title when client-id allocation is exhausted
- Keep current OpenAPI schema names
- Extend `ClientsEndpointsTests` with the missing contract assertions listed below
- Register the new handlers in `AddApiFeatures`
- Note the Clients slice layout in README

## Non-goals

- Changing public HTTP contracts, including 400 messages and the current Create `500` ProblemDetails
- Renaming Client DTO types
- Replacing `{ "error": "..." }` bodies with ProblemDetails
- MediatR / per-handler interfaces
- New EF schema or migrations
- OAuth authorize/token protocol work
- Regenerating the Angular client unless OpenAPI output actually changes
- Changing Auth, EndUsers, Roles, or Admins behavior

## Decisions already made

| Topic | Decision |
|--------|----------|
| Next Admin group | Clients |
| HTTP contract | Exact current routes, codes, bodies, and OpenAPI names |
| Slice style | One file per use case: endpoint + handler + operation types |
| Feature split | One `Clients/` module; rotate-secret is a sibling use-case file |
| Path | `Features/Admin/Clients/` with `ClientsEndpoints` inside that folder |
| Slice contents | `CreateClient.cs` holds request, validator, handler, endpoint; `UpdateClient.cs` holds request, handler, endpoint |
| Shared types | `Clients/Shared/` holds mappings and shared responses |
| Handler DI | Endpoint injects the concrete handler class |
| Validation | Create uses a filter; Update stays 404-first in the handler |
| Namespaces | `iM.SSO.Api.Features.Admin.Clients` for the whole feature |
| Libraries | Raw handlers; no MediatR / Mediator / Wolverine |

## Target layout

```
src/iM.SSO.Api/Features/Admin/
  Clients/
    ClientsEndpoints.cs
    ListClients.cs
    PaginateClients.cs
    PaginateArchivedClients.cs
    GetClient.cs
    GetArchivedClient.cs
    CreateClient.cs
    UpdateClient.cs
    DeleteClient.cs
    RepairClient.cs
    RotateClientSecret.cs
    Shared/
      ClientMappings.cs
      ClientResponse.cs
      ClientSecretResponse.cs
```

Remove after the slices exist:

- `Features/Admin/ClientsEndpointGroup.cs`

Client DTOs keep their current CLR names so OpenAPI schema names stay the same. `RoleSummary` lives with Admins.

`ClientsEndpoints` implements `IEndpointGroup` with a parameterless constructor. It maps `/api/admin/clients` with tag `AdminClients` and registers routes in the current order: list, paginate, paginate archive, get, get archive, create, update, delete, repair, rotate-secret.

All Clients files use namespace `iM.SSO.Api.Features.Admin.Clients`.

## Shared client types

These records keep their current shapes and CLR names:

```csharp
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

public sealed record ClientCreateRequest(
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool? IsEnabled);

public sealed record ClientUpdateRequest(
    string? Name,
    IReadOnlyList<string>? RedirectUris,
    int? RequestsPerSecond,
    bool? IsEnabled);

public sealed record ClientSecretResponse(
    string Id,
    string ClientId,
    string ClientSecret);
```

`ClientResponse` lives in `Clients/Shared/` because list, get, update, delete, and repair return that shape. `ClientSecretResponse` lives in `Clients/Shared/` because create and rotate-secret both return it. `ClientCreateRequest` and `ClientCreateValidator` live in `CreateClient.cs`. `ClientUpdateRequest` lives in `UpdateClient.cs`.

`ClientMappings` keeps the current helpers:

- `ToResponse` — never includes secret or hash
- `ToSecretResponse` — `id`, `clientId`, plaintext `clientSecret`
- `TryNormalizeRedirectUris` — require non-empty; trim; absolute http/https; reject fragments; reject empty entries; reject duplicates
- `TryValidateRps` — integer ≥ 1
- pagination — search on `clientId` and `name`; default `OrderBy(Name).ThenBy(ClientId)`; archive uses `IgnoreQueryFilters` and `IsDeleted`

## Request flow

```
HTTP
  → ClientsEndpoints
  → slice Endpoint
  → ValidationEndpointFilter on CreateClient only
  → Handler
  → AppDbContext / IPasswordHasher<ApplicationClient> / ClientIdGenerator / ClientSecretGenerator
  → ClientResponse, ClientResponse[], TableQueryResponse<ClientResponse>,
    or ClientSecretResponse
```

Each endpoint keeps the current `WithName`, summary, description, authorization policy, and `Produces` metadata.

| Operation | Route | Policy | Body filter |
|-----------|--------|--------|-------------|
| `ListClients` | `GET /api/admin/clients` | `CanReadClients` | none |
| `PaginateClients` | `POST /api/admin/clients/pagination` | `CanReadClients` | none |
| `PaginateArchivedClients` | `POST /api/admin/clients/pagination/archive` | `CanReadClients` | none |
| `GetClient` | `GET /api/admin/clients/{id}` | `CanReadClients` | none |
| `GetArchivedClient` | `GET /api/admin/clients/archive/{id}` | `CanReadClients` | none |
| `CreateClient` | `POST /api/admin/clients` | `CanManageClients` | `ClientCreateRequest` |
| `UpdateClient` | `PUT /api/admin/clients/{id}` | `CanManageClients` | none |
| `DeleteClient` | `DELETE /api/admin/clients/{id}` | `CanManageClients` | none |
| `RepairClient` | `GET /api/admin/clients/repair/{id}` | `CanManageClients` | none |
| `RotateClientSecret` | `POST /api/admin/clients/{id}/rotate-secret` | `CanManageClients` | none |

Handlers do not return `IResult`. List, get, update, delete, and repair never return the secret or hash.

## Validation

`ClientCreateValidator` lives in `CreateClient.cs` and applies the current Create payload checks, in this order:

1. blank name → `"Name is required."`
2. redirect URIs:
   - `"At least one redirect URI is required."`
   - `"Redirect URIs cannot contain empty values."`
   - `"Invalid redirect URI: {trimmed}"`
   - `"Redirect URI must not contain a fragment: {trimmed}"`
   - `"Redirect URI must be absolute http or https: {trimmed}"`
   - `"Redirect URIs must be distinct."`
3. RPS `< 1` → `"Requests per second must be at least 1."`

`ValidationEndpointFilter` returns the first error as `400` `{ "error": "<message>" }`.

`CreateClientHandler` does not re-run these payload checks. After validation it generates `clientId` from the name with `ClientIdGenerator`, retries on collision up to `ClientIdGenerator.MaxCreateAttempts`, hashes the secret, defaults `IsEnabled` to true when omitted, trims the name, ignores any caller-supplied `clientId`, and returns `200` `ClientSecretResponse`. If a unique id cannot be allocated, the endpoint returns `500` ProblemDetails with title `"Could not allocate a unique client id."`.

`UpdateClient` has no validation filter. The handler loads the active client first and returns missing → `404`. After that it keeps the current field checks:

- `Name` present and blank → `"Name cannot be empty."`
- `RedirectUris` present → same URI helper and messages as Create
- `RequestsPerSecond` present and `< 1` → `"Requests per second must be at least 1."`

This preserves 404-before-400 for Update. Update ignores `clientId`, does not rotate the secret, and returns `ClientResponse`.

## Handler outcomes

| Handler | Success | Other outcomes |
|---------|---------|----------------|
| List / Paginate / PaginateArchive | current payloads | none |
| Get / GetArchive / Delete / Repair | `ClientResponse` | missing → endpoint `404` |
| Create | `ClientSecretResponse` | id allocation exhausted → endpoint `500` |
| Update | `ClientResponse` | missing → `404`; field errors → `400` |
| RotateClientSecret | `ClientSecretResponse` | missing → `404` |

Create still returns `200`, matching today, not `201`.

Delete still soft-deletes and returns the archived `ClientResponse`. Repair still clears soft-delete on an archived client. Rotate still generates a new secret, replaces the stored hash, updates `UpdatedAt`, and returns the plaintext once.

## Errors

Keep:

- Current status codes
- Current `{ "error": "..." }` bodies:
  - `"Name is required."`
  - `"At least one redirect URI is required."`
  - `"Redirect URIs cannot contain empty values."`
  - `"Invalid redirect URI: {trimmed}"`
  - `"Redirect URI must not contain a fragment: {trimmed}"`
  - `"Redirect URI must be absolute http or https: {trimmed}"`
  - `"Redirect URIs must be distinct."`
  - `"Requests per second must be at least 1."`
  - `"Name cannot be empty."`
- The current Create `500` ProblemDetails title `"Could not allocate a unique client id."`
- Bare `404` with no body, matching today
- No global exception middleware in this pass

## DI

`AddApiFeatures` registers each of the ten Clients handlers as scoped. FluentValidation already scans the API assembly, so `ClientCreateValidator` is picked up automatically. `IPasswordHasher<ApplicationClient>` stays registered in Infrastructure. `ClientIdGenerator` and `ClientSecretGenerator` stay static helpers in Infrastructure.

## Testing

`ClientsEndpointsTests` remains the contract gate. Existing lifecycle, generated-id, caller-supplied-id ignore, frozen client id on update, legacy client id, unauthenticated create `401`, moderator create, secret-omission, and permissions-catalog tests stay.

Add assertions:

- Create with a blank name returns `400` and `{ "error": "Name is required." }`
- Create with empty redirect URIs returns `400` and `{ "error": "At least one redirect URI is required." }`
- Create with RPS `0` returns `400` and `{ "error": "Requests per second must be at least 1." }`
- Get missing id returns `404`
- Update missing id returns `404`
- Rotate missing id returns `404`

`dotnet test` on `iM.SSO.slnx` must pass. OpenAPI schema names stay `ClientResponse`, `ClientCreateRequest`, `ClientUpdateRequest`, and `ClientSecretResponse`. Tag stays `AdminClients`.

## README

Update the solution-layout note so Auth, EndUsers, Roles, Admins, and Clients use Endpoint → Handler slices.

## Success criteria

- Clients live under `Features/Admin/Clients/` with one file per use case
- Create request and validator live in `CreateClient.cs`; Update request lives in `UpdateClient.cs`
- Shared mappings and responses live in `Clients/Shared/`
- Namespace is `iM.SSO.Api.Features.Admin.Clients`
- `/api/admin/clients*` still returns the current JSON and status codes
- OpenAPI still exposes the current Client schema names and tag `AdminClients`
- `ClientsEndpointGroup` is gone
- Existing and extended Clients tests pass
