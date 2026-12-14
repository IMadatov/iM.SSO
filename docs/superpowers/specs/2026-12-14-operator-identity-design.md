# Operator Identity — Design

**Date:** 2026-12-14  
**Status:** Approved for implementation  
**Approach:** ASP.NET Identity + JWT + opaque refresh tokens; roles with permission claims

## Intent

Local Identity for **system operators** who manage iM.SSO. Not end users, not external IdPs (One.ID / Entra / Google).

## Goals

- Store operators with ASP.NET Identity on Postgres
- Role-based **permission claims** for later API protection
- Login and refresh token rotation
- Seed `admin` and `moderator` for development

## Non-goals

- Operator CRUD APIs (create/list/update)
- End-user Identity or OAuth authorization server
- Clients / Events feature APIs
- External federation

## Approaches considered

1. **ASP.NET Identity + JWT** (chosen) — hashing, lockout, roles ready; Identity tables now  
2. Custom user table + JWT — thinner schema; rebuild Identity features later  
3. Identity + cookies — poor fit for API + Scalar

## Model

### User

`ApplicationUser : IdentityUser<Guid>` with `DisplayName`, `IsActive`, `CreatedAt`.

### Roles and permissions

| Role | Permission claims |
|------|-------------------|
| `Admin` | `operators.manage`, `clients.manage`, `events.read` |
| `Moderator` | `clients.manage`, `events.read` |

Claim type: `permission`.  
Policies registered: `CanManageOperators`, `CanManageClients`, `CanReadEvents` (unused by endpoints in this slice except readiness).

### Refresh tokens

Table `operator_refresh_tokens`:

- `Id`, `UserId`, `TokenHash`, `ExpiresAt`, `CreatedAt`, `RevokedAt`, `ReplacedByTokenId`
- Opaque token returned to client; only hash stored
- Refresh **rotates**: revoke old, issue new access + refresh

### Token lifetimes

- Access JWT: **60 minutes**
- Refresh: **7 days**

## API

### `POST /api/operators/login`

Request: `{ "username", "password" }`  
Response (success):

```json
{ "accessToken": "...", "refreshToken": "...", "expiresAt": "..." }
```

`expiresAt` is the access-token expiry (UTC).  
401 on bad credentials or inactive user. Roles/permissions live in JWT claims only.

### `POST /api/operators/refresh`

Request: `{ "refreshToken" }`  
Response: same three fields.  
401 if missing, expired, revoked, or reuse after rotation.

## Seed

| Username | Role | Password |
|----------|------|----------|
| `admin` | `Admin` | `Qwerty123$` |
| `moderator` | `Moderator` | `Qwerty123$` |

Seed only when no users exist. Password also overridable via config (`Seed:OperatorPassword`) for non-dev environments; default matches table above.

## Placement

- `Common/Identity` — user, roles, permissions, policies  
- `Common/Persistence` — IdentityDbContext, refresh entity, migration, initializer  
- `Features/Operators` — Login, Refresh endpoints  
- `Program.cs` — Identity, JWT auth, policies, migrate/seed

## Testing

- Unit: permission map for Admin vs Moderator  
- Smoke: assembly still loads  
- Manual: login + refresh via Scalar after Aspire run

## Success criteria

- Migrate + seed creates Identity schema and two operators  
- Login returns only `accessToken`, `refreshToken`, `expiresAt`  
- Access JWT validates and contains role + permission claims  
- Refresh rotates and invalidates the previous refresh token  
