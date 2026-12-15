# Admin Application Clients UI — Design

**Date:** 2026-12-15  
**Status:** approved  
**Approach:** Mirror Admins/Roles under System — list/archive + dialog form + one-time secret modal; Orval `AdminClientsService`; `clients.read` / `clients.manage`

**API contract:** `docs/superpowers/specs/2026-12-15-admin-clients-design.md`

## Intent

Fuse admin UI so operators can fully manage OAuth **application clients** registered via `/api/admin/clients` (create, edit, archive/repair, rotate secret), without OAuth protocol UI.

## Goals

- System module `clients` parallel to `admins` / `roles`
- Active list + archive list with repair
- Create/edit dialog; rotate-secret action
- One-time **secret modal** (Copy + dismiss) after create and rotate
- Nav entry; permission gates `clients.read` / `clients.manage`
- Orval-generated client wired through grid/CRUD services
- Transloco keys under `admin.system.clients.*`

## Non-goals

- End-user OAuth authorize / consent / token UI
- Events / audit screens
- Redesign of shared grid / `BaseCrudService` / Fuse chrome
- Public-client (no secret) flows
- Enforcing RPS in the UI beyond displaying/editing the stored limit

## Screens

| Route / UI | Behavior |
|------------|----------|
| `/clients` | Active grid: search; columns `clientId`, `name`, `requestsPerSecond`, `isEnabled`, `createdAt` |
| Archive mode | Same pattern as Admins — archive pagination; repair restores |
| Form dialog | Fields: `clientId`, `name`, redirect URIs, `requestsPerSecond`, `isEnabled` |
| Rotate | On edit (manage only): call rotate API → open secret modal |
| Create success | On create response with `clientSecret` → open secret modal (do not put secret in form model) |
| Secret modal | Show `clientId` + `clientSecret`; Copy; “shown once” warning; Close only |

`/clients/:id` redirects to `/clients` (dialog open via list, same as admins/roles).

## Permissions

| Capability | Permission |
|------------|------------|
| See list / open read-only form | `clients.read` |
| Create, update, delete, repair, rotate | `clients.manage` |

Hide write actions when `!clients.manage`. Mirror Admins’ `canRead` / `canWrite` computeds (`UserService.hasPermission`).

## Data & services

- Finish/commit OpenAPI + Orval `admin-clients` generation (stubs may already exist uncommitted)
- `ClientGridService` extends shared grid/`BaseCrud` patterns used by `AdminGridService` / `RoleGridService`
- Map Orval DTOs: `ClientResponse`, `ClientCreateRequest`, `ClientUpdateRequest`, `ClientSecretResponse`
- Redirect URIs in the form: **textarea, one URI per line**; split/trim on save; join with newlines when loading
- API validation errors (400/409) surfaced like other admin forms

## Navigation & routing

- Add **Clients** to `defaultNavigation` / compact / futuristic / horizontal (same set as Admins/Roles)
- `system.routes.ts`: `clients` + `clients/:id` → redirect to `clients`
- Lazy/list component registration consistent with existing system routes

## i18n

Transloco namespace `admin.system.clients.*` for titles, fields, empty states, secret modal copy, rotate confirm (if confirm dialog used), archive/repair labels — parallel structure to `admin.system.admins` / `roles`.

## Testing

Match Admins FE test depth:

- Prefer a small unit/component check if the project already tests list permission gates or form save mapping
- Otherwise plan carries a manual checklist: list loads, create → secret modal, rotate → new secret, archive/repair, manage-gated buttons hidden without `clients.manage`

## Success criteria

- Operator with `clients.manage` can create a client, copy the secret once, edit redirects/RPS/enabled, rotate secret, archive and repair
- Operator with only `clients.read` can list/view but not mutate
- No secret appears in list/get/form model after modal close
- No OAuth protocol screens added
