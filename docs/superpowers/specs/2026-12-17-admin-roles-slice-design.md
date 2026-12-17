# Admin Roles slice conversion — Design

**Date:** 2026-12-17  
**Status:** approved  
**Approach:** Convert Admin Roles to the Auth/EndUsers folder pattern. Keep the current `/api/admin/roles*` and `/api/admin/permissions` HTTP contract, including error strings and OpenAPI schema names.

## Intent

Auth and EndUsers already live in per-use-case folders. Roles is the first Admin group because it is the smallest CRUD + archive set. Existing routes, status codes, JSON bodies, OpenAPI operation names, tag `AdminRoles`, and schema names stay the contract.

## Goals

- Replace `RolesEndpointGroup` with `RolesEndpoints` implementing `IEndpointGroup`
- Move each Roles use case into `Features/Admin/Roles/{UseCase}/`
- Use file-scoped namespaces that match folders
- Attach `ValidationEndpointFilter<RoleWriteRequest>` on Create and Update
- Keep current 200 / 400 / 404 / 409 JSON, including error strings
- Keep OpenAPI schema names `RoleResponse` and `RoleWriteRequest`
- Keep `RolesEndpointsTests` green and add the missing contract assertions listed below
- Register Roles handlers in `AddApiFeatures`
- Note the Roles slice layout in README

## Non-goals

- Converting Clients or Admins
- Changing public HTTP contracts, including 400 / 409 messages
- Renaming `RoleResponse` or `RoleWriteRequest`
- Replacing `{ "error": "..." }` bodies with ProblemDetails
- MediatR / per-handler interfaces
- New EF schema or migrations
- Changing Auth, EndUsers, Clients, or Admins behavior

## Decisions already made

| Topic | Decision |
|--------|----------|
| Next Admin group | Roles |
| Slice style | Full folders: Endpoint + Handler, plus Validator on Create/Update |
| Handler DI | Endpoint injects the concrete handler class |
| HTTP contract | Exact current routes, codes, bodies, and OpenAPI names |
| Validation | Real Create/Update rules; uniqueness and 404 stay in handlers |
| Namespaces | Folder-aligned, file-scoped |

## Target layout

```
src/iM.SSO.Api/Features/Admin/
  AdminDtos.cs
  AdminsEndpointGroup.cs
  ClientsEndpointGroup.cs
  RolesEndpoints.cs
  Roles/
    RoleMappings.cs
    RoleResponse.cs
    RoleWriteRequest.cs
    RoleWriteValidator.cs
    ListRoles/
      ListRolesEndpoint.cs
      ListRolesHandler.cs
    PaginateRoles/
      PaginateRolesEndpoint.cs
      PaginateRolesHandler.cs
    PaginateArchivedRoles/
      PaginateArchivedRolesEndpoint.cs
      PaginateArchivedRolesHandler.cs
    GetRole/
      GetRoleEndpoint.cs
      GetRoleHandler.cs
    GetArchivedRole/
      GetArchivedRoleEndpoint.cs
      GetArchivedRoleHandler.cs
    CreateRole/
      CreateRoleEndpoint.cs
      CreateRoleHandler.cs
    UpdateRole/
      UpdateRoleEndpoint.cs
      UpdateRoleHandler.cs
    DeleteRole/
      DeleteRoleEndpoint.cs
      DeleteRoleHandler.cs
    RepairRole/
      RepairRoleEndpoint.cs
      RepairRoleHandler.cs
    ListPermissionCatalog/
      ListPermissionCatalogEndpoint.cs
      ListPermissionCatalogHandler.cs
```

Remove after the slices exist:

- `Features/Admin/RolesEndpointGroup.cs`

`AdminDtos.cs` keeps `RoleSummary` and the Admin/Client DTOs. `RoleResponse` and `RoleWriteRequest` move to `Roles/` and keep those type names.

`RolesEndpoints` implements `IEndpointGroup` with a parameterless constructor. It maps `/api/admin/roles`, tag `AdminRoles`, calls each slice `Map`, and also maps `GET /api/admin/permissions` through `ListPermissionCatalogEndpoint`.

Namespaces:

- `RolesEndpoints.cs` → `iM.SSO.Api.Features.Admin`
- Shared Roles files under `Roles/` → `iM.SSO.Api.Features.Admin.Roles`
- Files under `Roles/{UseCase}/` → `iM.SSO.Api.Features.Admin.Roles.{UseCase}`

## Shared Roles types

`RoleResponse` and `RoleWriteRequest` keep their current shapes:

```csharp
public sealed record RoleResponse(
    string Id,
    string Name,
    IReadOnlyList<string> Permissions,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt);

public sealed record RoleWriteRequest(string Name, IReadOnlyList<string>? Permissions);
```

`RoleMappings.ToResponse` keeps the current projection, including permission keys ordered with `StringComparer.Ordinal`.

Paginate handlers may share query logic from `RoleMappings` or a small helper in `Roles/`. Active pagination uses `db.Roles`. Archive pagination uses `IgnoreQueryFilters()` and `IsDeleted`. Search, filters, sort, page, and default `OrderBy(Name)` stay as today.

## Request flow

```
HTTP
  → RolesEndpoints
  → slice Endpoint
  → ValidationEndpointFilter<RoleWriteRequest> on Create/Update only
  → Handler
  → AppDbContext / Permissions catalog
  → RoleResponse, RoleResponse[], TableQueryResponse<RoleResponse>, or PermissionGroup[]
```

Each endpoint keeps the current `WithName`, summary, description, authorization policy, and `Produces` metadata.

| Operation | Route | Policy | Body filter |
|-----------|--------|--------|-------------|
| `ListRoles` | `GET /api/admin/roles` | `CanReadRoles` | none |
| `PaginateRoles` | `POST /api/admin/roles/pagination` | `CanReadRoles` | none |
| `PaginateArchivedRoles` | `POST /api/admin/roles/pagination/archive` | `CanReadRoles` | none |
| `GetRole` | `GET /api/admin/roles/{id}` | `CanReadRoles` | none |
| `GetArchivedRole` | `GET /api/admin/roles/archive/{id}` | `CanReadRoles` | none |
| `CreateRole` | `POST /api/admin/roles` | `CanWriteRoles` | `RoleWriteRequest` |
| `UpdateRole` | `PUT /api/admin/roles/{id}` | `CanWriteRoles` | `RoleWriteRequest` |
| `DeleteRole` | `DELETE /api/admin/roles/{id}` | `CanWriteRoles` | none |
| `RepairRole` | `GET /api/admin/roles/repair/{id}` | `CanWriteRoles` | none |
| `ListPermissionCatalog` | `GET /api/admin/permissions` | `CanReadRoles` | none |

## Validation

`RoleWriteValidator` applies the current Create/Update checks:

- `string.IsNullOrWhiteSpace(Name)` → `"Name is required."`
- each permission is non-blank and `Permissions.IsKnown` → otherwise `"Unknown permission: {permission}"`

`ValidationEndpointFilter` returns the first error as `400` `{ "error": "<message>" }`.

Create and Update handlers do not re-run these payload checks. `Permissions == null` is still treated as an empty list after validation succeeds.

## Handler outcomes

Handlers do not return `IResult`.

| Handler | Success | Other outcomes |
|---------|---------|----------------|
| List / Paginate / PaginateArchive / ListPermissionCatalog | current payloads | none |
| Get / GetArchive / Delete / Repair | `RoleResponse` | missing → endpoint `404` |
| Create | `RoleResponse` | duplicate name → `409` `{ "error": "Role name already exists." }` |
| Update | `RoleResponse` | missing → `404`; duplicate name → `409` `{ "error": "Role name already exists." }` |

Create and Update trim `Name` and store `NormalizedName` as `ToUpperInvariant()`. Duplicate checks stay on `NormalizedName`. Update excludes the current role id. Create still returns `200`, matching today, not `201`.

Delete still soft-deletes and returns the archived `RoleResponse`. Repair still clears soft-delete on an archived role.

## Errors

Keep:

- Current status codes
- Current `{ "error": "..." }` bodies
- Bare `404` with no body, matching today
- No global exception middleware in this pass

## DI

`AddApiFeatures` registers each Roles handler as scoped. FluentValidation already scans the API assembly, so `RoleWriteValidator` is picked up automatically.

## Testing

`RolesEndpointsTests` remains the contract gate and is extended to assert:

- Permission catalog returns `200` and includes resource `role`
- Create with known permissions returns `200` and an id
- List returns `200`
- Create with unknown permission returns `400` and `{ "error": "Unknown permission: not.real" }`
- Create with blank name returns `400` and `{ "error": "Name is required." }`
- Duplicate role name returns `409` and `{ "error": "Role name already exists." }`
- Get missing id returns `404`

`dotnet test` on `iM.SSO.slnx` must pass. OpenAPI schema names for role DTOs stay `RoleResponse` and `RoleWriteRequest`.

## README

Update the solution-layout note so Auth, EndUsers, and Roles use slices. Clients and Admins remain endpoint groups until the next pass.

## Success criteria

- Roles lives in `RolesEndpoints` + `Roles/{UseCase}/`
- Namespaces match folders
- `/api/admin/roles*` and `/api/admin/permissions` still return the current JSON and status codes
- OpenAPI still exposes `RoleResponse` and `RoleWriteRequest`
- Clients and Admins still use `*EndpointGroup`
- Existing API tests pass
