# Admin Application Clients — Design

**Date:** 2026-12-15  
**Status:** approved  
**Approach:** Mirror Admins VSA — `ApplicationClient : EntityBase` + `/api/admin/clients` CRUD/archive/repair + rotate-secret; hashed secret shown once; Guid + admin-chosen `clientId`; JSON redirect URIs; store RPS only

## Intent

Admin-managed OAuth **application clients** (apps, not people). Backend registration and control so departmental apps can be enrolled before authorize/token protocol work.

## Goals

- `ApplicationClient` entity + EF migration
- Admin APIs under `/api/admin/clients` (list, paginate, archive, CRUD, repair, rotate secret)
- Client secret hashed at rest; plaintext returned **only** on create and rotate
- Permissions: add `clients.read`; keep `clients.manage` for mutations
- Integration tests + OpenAPI (`AdminClients` tag)

## Non-goals

- Admin UI / Orval client generation (follow-up)
- OAuth authorize → code → token → userinfo
- Grant types, scopes, public vs confidential client types
- Events / audit log of credential changes
- Enforcing `requestsPerSecond` at runtime (persist the limit only)

## Data model

### `ApplicationClient : EntityBase`

| Field | Notes |
|--------|--------|
| `Id` | `Guid` — admin route key |
| `ClientId` | Admin-chosen OAuth client id; unique; store normalized (trim + lower invariant) |
| `Name` | Human display name |
| `ClientSecretHash` | ASP.NET `IPasswordHasher<ApplicationClient>`; never returned |
| `RedirectUris` | `string[]` JSON column |
| `RequestsPerSecond` | `int` ≥ 1 |
| `IsEnabled` | Disable without archiving |
| `EntityBase` | Soft-delete + audit (`CreatedAt` / `UpdatedAt` / `DeletedAt` / …) |

**Unique index** on normalized `ClientId` across **all** rows (including soft-deleted). Reuse after archive requires changing or permanently removing the old row — no silent reclaim.

## Auth

- Catalog: add `clients.read`; keep `clients.manage`
- Policies: `CanReadClients` → `clients.read`; `CanManageClients` → `clients.manage` (already present)
- Seed Moderator: `admin.read`, `clients.read`, `clients.manage`, `events.read`, `role.read`
- Admin role remains `*`

## API

Base: `/api/admin/clients` · OpenAPI tag `AdminClients`

| Method | Path | Auth | Success |
|--------|------|------|---------|
| GET | `/` | `clients.read` | `ClientResponse[]` (active) |
| POST | `/pagination` | `clients.read` | `TableQueryResponse<ClientResponse>` |
| POST | `/pagination/archive` | `clients.read` | archived table query |
| GET | `/{id:guid}` | `clients.read` | `ClientResponse` (active) |
| GET | `/archive/{id:guid}` | `clients.read` | archived `ClientResponse` |
| POST | `/` | `clients.manage` | `ClientSecretResponse` |
| PUT | `/{id:guid}` | `clients.manage` | `ClientResponse` |
| DELETE | `/{id:guid}` | `clients.manage` | soft-delete |
| GET | `/repair/{id:guid}` | `clients.manage` | restore → `ClientResponse` (same shape as Admins/Roles) |
| POST | `/{id:guid}/rotate-secret` | `clients.manage` | `ClientSecretResponse` |

### DTOs

```text
ClientResponse:
  id, clientId, name, redirectUris[], requestsPerSecond, isEnabled,
  createdAt, updatedAt, deletedAt?

ClientCreateRequest:
  clientId, name, redirectUris[], requestsPerSecond, isEnabled? (default true)

ClientUpdateRequest:
  clientId?, name?, redirectUris?, requestsPerSecond?, isEnabled?
  (no secret)

ClientSecretResponse:
  id, clientId, clientSecret
```

`ClientResponse` and list/get paths **never** include secret or hash.

### Validation rules

- `clientId`: required, non-empty after trim; normalized for storage and uniqueness
- `name`: required, non-empty
- `redirectUris`: required non-empty on create; each must be an absolute URI; reject fragments; reject duplicates (normalized)
- `requestsPerSecond`: integer ≥ 1
- Secret: cryptographically random (~32 bytes, URL-safe base64 or similar); hash via `IPasswordHasher<ApplicationClient>`; plaintext never written to logs

### Secret lifecycle

1. **Create** — generate secret → hash → persist → return `ClientSecretResponse` once  
2. **Rotate** — generate new secret → replace hash → return once; old secret invalid for future protocol verification  
3. **Update / get / list** — never touch or return secret

## Implementation notes

- `Features/Admin/ClientsEndpointGroup.cs`; client DTOs live in existing `AdminDtos.cs` (same as roles/admins)
- Register `IPasswordHasher<ApplicationClient>` like operators
- EF: JSON conversion for `RedirectUris` (same pattern as other JSON columns if any; otherwise Npgsql/SQL Server JSON mapping already used in the project)
- Filter soft-deleted with existing global filters / `IgnoreQueryFilters` for archive paths (match Admins)

## Tests

Integration tests (authed client factory, same style as roles/admins):

- `clients.read` can list/paginate; without `clients.manage` cannot create/update/delete/rotate/repair
- Create returns plaintext secret once; subsequent get/list omit it; persistence stores hash only
- Duplicate `clientId` → conflict; invalid redirect URIs → 400
- Soft-delete appears in archive pagination; repair restores to active
- Rotate returns a new secret; verifying the new plaintext against the stored hash succeeds (and conceptually invalidates the old one)
- Update can toggle `isEnabled` and change redirects/RPS without rotating secret

## Success criteria

- Migration adds `ApplicationClients` (name per EF conventions)
- OpenAPI documents `AdminClients` routes above
- Moderator seed includes `clients.read` and `clients.manage`
- No FE, Orval, or OAuth protocol endpoints in this slice
