# Admin operators slice conversion — Design

**Date:** 2026-12-17  
**Status:** approved  
**Approach:** Convert Admin operators from `AdminsEndpointGroup` to Auth-style slices nested under `Features/Admin/Admins/`. Keep the current `/api/admin/admins*` HTTP contract, including error strings and OpenAPI schema names.

## Intent

Auth, EndUsers, and Roles already live in per-use-case folders. Operators are the remaining large Admin group: CRUD + archive, security, and sessions. Existing routes, status codes, JSON bodies, OpenAPI operation names, tag `AdminOperators`, and schema names stay the contract.

## Goals

- Replace `AdminsEndpointGroup` with three `IEndpointGroup` mappers under `Admins/`
- Split operator work into CRUD/archive, security, and sessions
- Move each use case into its own Endpoint + Handler folder
- Use file-scoped namespaces that match folders
- Attach `ValidationEndpointFilter` on Create and SetPassword only
- Keep current 200 / 400 / 404 / 409 JSON, including error strings
- Keep current OpenAPI schema names
- Add Admins, AdminSecurity, and AdminSessions contract tests
- Register the new handlers in `AddApiFeatures`
- Note the Admins slice layout in README

## Non-goals

- Converting Clients
- Changing public HTTP contracts, including 400 / 409 messages
- Renaming Admin DTO types
- Replacing `{ "error": "..." }` bodies with ProblemDetails
- MediatR / per-handler interfaces
- New EF schema or migrations
- Changing Auth, EndUsers, Roles, or Clients behavior
- Regenerating the Angular client unless OpenAPI output actually changes

## Decisions already made

| Topic | Decision |
|--------|----------|
| Next Admin group | Operators / Admins |
| HTTP contract | Exact current routes, codes, bodies, and OpenAPI names |
| Slice style | Full folders: Endpoint + Handler |
| Feature split | CRUD/archive, security, and sessions |
| Path | All three features live under `Features/Admin/Admins/` |
| Mappers | `AdminsEndpoints`, `AdminSecurityEndpoints`, `AdminSessionsEndpoints` live inside their folders |
| Handler DI | Endpoint injects the concrete handler class |
| Validation | Create and SetPassword use filters; Update stays 404-first in the handler |
| Namespaces | Folder-aligned, file-scoped |

## Target layout

```
src/iM.SSO.Api/Features/Admin/
  AdminDtos.cs
  ClientsEndpointGroup.cs
  Admins/
    AdminsEndpoints.cs
    AdminMappings.cs
    AdminResponse.cs
    SuccessResponse.cs
    AdminCreateRequest.cs
    AdminUpdateRequest.cs
    AdminCreateValidator.cs
    ListAdmins/
      ListAdminsEndpoint.cs
      ListAdminsHandler.cs
    PaginateAdmins/
      PaginateAdminsEndpoint.cs
      PaginateAdminsHandler.cs
    PaginateArchivedAdmins/
      PaginateArchivedAdminsEndpoint.cs
      PaginateArchivedAdminsHandler.cs
    GetAdmin/
      GetAdminEndpoint.cs
      GetAdminHandler.cs
    GetArchivedAdmin/
      GetArchivedAdminEndpoint.cs
      GetArchivedAdminHandler.cs
    CreateAdmin/
      CreateAdminEndpoint.cs
      CreateAdminHandler.cs
    UpdateAdmin/
      UpdateAdminEndpoint.cs
      UpdateAdminHandler.cs
    DeleteAdmin/
      DeleteAdminEndpoint.cs
      DeleteAdminHandler.cs
    RepairAdmin/
      RepairAdminEndpoint.cs
      RepairAdminHandler.cs
    AdminSecurity/
      AdminSecurityEndpoints.cs
      SetBlockedRequest.cs
      SetRolesRequest.cs
      SetPasswordRequest.cs
      SetPasswordValidator.cs
      SetAdminBlocked/
        SetAdminBlockedEndpoint.cs
        SetAdminBlockedHandler.cs
      SetAdminRoles/
        SetAdminRolesEndpoint.cs
        SetAdminRolesHandler.cs
      SetAdminPassword/
        SetAdminPasswordEndpoint.cs
        SetAdminPasswordHandler.cs
    AdminSessions/
      AdminSessionsEndpoints.cs
      SessionResponse.cs
      RevokedCountResponse.cs
      ListAdminSessions/
        ListAdminSessionsEndpoint.cs
        ListAdminSessionsHandler.cs
      RevokeAdminSessions/
        RevokeAdminSessionsEndpoint.cs
        RevokeAdminSessionsHandler.cs
      RevokeAdminSession/
        RevokeAdminSessionEndpoint.cs
        RevokeAdminSessionHandler.cs
```

Remove after the slices exist:

- `Features/Admin/AdminsEndpointGroup.cs`

`AdminDtos.cs` keeps `RoleSummary` and the Client DTOs. Operator DTOs move under `Admins/` and keep their current type names.

Each mapper implements `IEndpointGroup` with a parameterless constructor. All three map `/api/admin/admins` with tag `AdminOperators` and register only their own routes, in the current order.

Namespaces:

- `Admins/` shared files and CRUD use cases → `iM.SSO.Api.Features.Admin.Admins` and `iM.SSO.Api.Features.Admin.Admins.{UseCase}`
- `Admins/AdminSecurity/` → `iM.SSO.Api.Features.Admin.Admins.AdminSecurity` and `...AdminSecurity.{UseCase}`
- `Admins/AdminSessions/` → `iM.SSO.Api.Features.Admin.Admins.AdminSessions` and `...AdminSessions.{UseCase}`

## Shared operator types

These records keep their current shapes and CLR names:

```csharp
public sealed record AdminResponse(
    string Id,
    string Email,
    string Name,
    bool IsBlocked,
    DateTimeOffset? LastLoginAt,
    IReadOnlyList<string> RoleIds,
    IReadOnlyList<RoleSummary> Roles,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt);

public sealed record AdminCreateRequest(
    string Email,
    string Name,
    string Password,
    IReadOnlyList<string>? RoleIds);

public sealed record AdminUpdateRequest(
    string? Email,
    string? Name,
    IReadOnlyList<string>? RoleIds);

public sealed record SetBlockedRequest(bool IsBlocked);
public sealed record SetRolesRequest(IReadOnlyList<string>? RoleIds);
public sealed record SetPasswordRequest(string Password);

public sealed record SessionResponse(
    string Id,
    string DeviceId,
    string? DeviceName,
    string? Platform,
    string? Os,
    string? AppVersion,
    string? Ip,
    string? UserAgent,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset? ExpiresAt,
    bool IsCurrent);

public sealed record RevokedCountResponse(int Revoked);
public sealed record SuccessResponse(bool Success);
```

`AdminResponse` and `SuccessResponse` live in `Admins/` because security and sessions also return those shapes. `AdminResponse` continues to use `RoleSummary` from `AdminDtos.cs`.

`AdminMappings` keeps the current helpers:

- `ToResponse` — active roles only, ordered by name; `IsBlocked = !IsActive`
- `LoadUsersQuery` — active vs archive, includes `UserRoles` and `Role`
- `ParseRoleIds` — distinct parseable GUIDs; invalid values are dropped
- `RolesExistAsync` — empty list is valid; otherwise every id must exist in `db.Roles`
- `MapSortField` — `name` → `DisplayName`, `isBlocked` → `IsActive`, plus email/createdAt/updatedAt/lastLoginAt
- pagination — search on email/display name/user name; `isBlocked` filter mapped onto `IsActive`; default `OrderBy(Email)`

## Request flow

```
HTTP
  → AdminsEndpoints | AdminSecurityEndpoints | AdminSessionsEndpoints
  → slice Endpoint
  → ValidationEndpointFilter on CreateAdmin and SetAdminPassword only
  → Handler
  → AppDbContext / IPasswordHasher<User> / IOperatorTokenService
  → AdminResponse, AdminResponse[], TableQueryResponse<AdminResponse>,
    SessionResponse[], SuccessResponse, or RevokedCountResponse
```

Each endpoint keeps the current `WithName`, summary, description, authorization policy, and `Produces` metadata.

| Feature | Operation | Route | Policy | Body filter |
|---------|-----------|--------|--------|-------------|
| Admins | `ListAdmins` | `GET /api/admin/admins` | `CanReadAdmins` | none |
| Admins | `PaginateAdmins` | `POST /api/admin/admins/pagination` | `CanReadAdmins` | none |
| Admins | `PaginateArchivedAdmins` | `POST /api/admin/admins/pagination/archive` | `CanReadAdmins` | none |
| Admins | `GetAdmin` | `GET /api/admin/admins/{id}` | `CanReadAdmins` | none |
| Admins | `GetArchivedAdmin` | `GET /api/admin/admins/archive/{id}` | `CanReadAdmins` | none |
| Admins | `CreateAdmin` | `POST /api/admin/admins` | `CanWriteAdmins` | `AdminCreateRequest` |
| Admins | `UpdateAdmin` | `PUT /api/admin/admins/{id}` | `CanWriteAdmins` | none |
| Admins | `DeleteAdmin` | `DELETE /api/admin/admins/{id}` | `CanWriteAdmins` | none |
| Admins | `RepairAdmin` | `GET /api/admin/admins/repair/{id}` | `CanWriteAdmins` | none |
| AdminSecurity | `SetAdminBlocked` | `PUT /api/admin/admins/{id}/block` | `CanWriteAdmins` | none |
| AdminSecurity | `SetAdminRoles` | `PUT /api/admin/admins/{id}/role` | `CanWriteAdmins` | none |
| AdminSecurity | `SetAdminPassword` | `PUT /api/admin/admins/{id}/password` | `CanWriteAdmins` | `SetPasswordRequest` |
| AdminSessions | `ListAdminSessions` | `GET /api/admin/admins/{id}/sessions` | `CanReadAdmins` | none |
| AdminSessions | `RevokeAdminSessions` | `DELETE /api/admin/admins/{id}/sessions` | `CanWriteAdmins` | none |
| AdminSessions | `RevokeAdminSession` | `DELETE /api/admin/admins/{id}/sessions/{sessionId}` | `CanWriteAdmins` | none |

## Validation

`AdminCreateValidator` applies the current Create payload checks. Any failure uses `"Invalid admin payload."`:

- email, name, or password is blank
- password length is outside 8..200
- trimmed name length is greater than 120

`SetPasswordValidator` applies the current password checks. Any failure uses `"Invalid password."`:

- password is blank
- password length is outside 8..200

`ValidationEndpointFilter` returns the first error as `400` `{ "error": "<message>" }`.

Create and SetPassword handlers do not re-run these payload checks. Duplicate email and missing roles stay in `CreateAdminHandler` because they need the database. Create checks duplicate email before missing roles, matching today.

`UpdateAdmin` has no validation filter. The handler loads the operator first and returns missing → `404`. After that it keeps the current field checks:

- `Email` present and blank → `"Email is required."`
- `Name` present and blank or trimmed length > 120 → `"Invalid name."`
- `RoleIds` present and any role missing → `"One or more roles were not found."`
- duplicate email excluding the current id → `409` `{ "error": "Email already exists." }`

This preserves 404-before-400 for Update.

`SetAdminRoles` keeps missing-role validation in the handler after the 404 check, with `"One or more roles were not found."`.

## Handler outcomes

Handlers do not return `IResult`.

| Handler | Success | Other outcomes |
|---------|---------|----------------|
| List / Paginate / PaginateArchive | current payloads | none |
| Get / GetArchive / Delete / Repair / SetBlocked | `AdminResponse` | missing → endpoint `404` |
| Create | `AdminResponse` | duplicate email → `409`; missing roles → `400` |
| Update | `AdminResponse` | missing → `404`; field errors → `400`; duplicate email → `409` |
| SetRoles | `AdminResponse` | missing → `404`; missing roles → `400` |
| SetPassword | `SuccessResponse(true)` | missing → `404` |
| ListSessions | `SessionResponse[]` | missing operator → `404` |
| RevokeSessions | `RevokedCountResponse` | missing operator → `404` |
| RevokeSession | `SuccessResponse(true)` | missing operator or session → `404` |

Create still returns `200`, matching today, not `201`. Create trims email and name, stores normalized email/user name as `ToUpperInvariant()`, hashes the password, and assigns parsed role ids.

Delete still soft-deletes, sets `IsActive = false`, revokes all sessions, and returns the archived `AdminResponse`. Repair still clears soft-delete on an archived operator and does not change `IsActive`.

SetBlocked sets `IsActive = !IsBlocked` and revokes sessions when blocking. SetPassword hashes the new password and revokes all sessions.

ListSessions still returns only unrevoked, unexpired tokens, grouped by `SessionId`, with the current placeholder device fields and `IsCurrent: false`.

## Errors

Keep:

- Current status codes
- Current `{ "error": "..." }` bodies:
  - `"Invalid admin payload."`
  - `"Email already exists."`
  - `"One or more roles were not found."`
  - `"Email is required."`
  - `"Invalid name."`
  - `"Invalid password."`
- Bare `404` with no body, matching today
- No global exception middleware in this pass

## DI

`AddApiFeatures` registers each new handler as scoped: nine Admins handlers, three AdminSecurity handlers, and three AdminSessions handlers. FluentValidation already scans the API assembly, so the new validators are picked up automatically. `IPasswordHasher<User>` and `IOperatorTokenService` stay registered in Infrastructure.

## Testing

Add three test classes using `AuthWebApplicationFactory`:

`AdminsEndpointsTests`:

- Create returns `200` and an id
- List returns `200`
- Create with a blank email/name/password or short password returns `400` and `{ "error": "Invalid admin payload." }`
- Duplicate email returns `409` and `{ "error": "Email already exists." }`
- Get missing id returns `404`

`AdminSecurityEndpointsTests`:

- Set password shorter than 8 characters returns `400` and `{ "error": "Invalid password." }`
- Set roles with a missing role id returns `400` and `{ "error": "One or more roles were not found." }`
- Block then get shows `isBlocked: true`

`AdminSessionsEndpointsTests`:

- After sign-in, list sessions for that operator returns `200`
- Revoke missing session returns `404`

`dotnet test` on `iM.SSO.slnx` must pass. OpenAPI schema names stay `AdminResponse`, `AdminCreateRequest`, `AdminUpdateRequest`, `SetBlockedRequest`, `SetRolesRequest`, `SetPasswordRequest`, `SessionResponse`, `RevokedCountResponse`, and `SuccessResponse`.

## README

Update the solution-layout note so Auth, EndUsers, Roles, and Admins use slices. Clients remains an endpoint group until the next pass.

## Success criteria

- Operators live under `Features/Admin/Admins/` with CRUD, `AdminSecurity/`, and `AdminSessions/`
- Namespaces match folders
- `/api/admin/admins*` still returns the current JSON and status codes
- OpenAPI still exposes the current Admin schema names and tag `AdminOperators`
- Clients still uses `ClientsEndpointGroup`
- New and existing API tests pass
