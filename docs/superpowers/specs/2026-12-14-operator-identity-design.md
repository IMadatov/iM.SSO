# Operator Identity — Design

**Date:** 2026-12-14  
**Status:** approved (revised for FE paths; tokens-only auth responses)  
**Approach:** `User : EntityBase` + JWT + rotating refresh; **role → permission map in code (A)**; **`/api/auth/*` paths**; **no `AuthResponse.user`**

## Intent

Local auth for **admin-console operators**. Paths align with FE core auth; **sign-in / refresh / sign-in-with-token return tokens only**. Profile and permissions come from **`GET auth/me`** (and JWT claims for API authorization).

## Goals

- `/api/auth/*` for sign-in, refresh, session restore, sign-out, me
- Role → permissions in code (A); `*` = all for Admin
- Login + refresh rotation + sign-out
- Seed admin / moderator

## Non-goals

- Embedding `user` on token responses (`AuthResponse` with user) — **not used**
- Operator/admin CRUD, navigation, notifications, uploads
- Forgot/reset mail flow (stubs OK)
- End-user SSO / Identity EF schema

## API

Base: `/api/auth/...`

| Method | Path | Body | Success |
|--------|------|------|---------|
| POST | `auth/sign-in` | `{ email, password }` | `TokenResponse` |
| POST | `auth/refresh` | `{ refreshToken }` | `TokenResponse` |
| POST | `auth/sign-in-with-token` | `{ accessToken }` | `TokenResponse` |
| POST | `auth/sign-out` | Bearer | `{ success: true }` |
| GET | `auth/me` | Bearer | `MeResponse` |
| POST | `auth/forgot-password` | `{ email }` | 200 empty |
| POST | `auth/reset-password` | `{ token, password }` | stub |

### `TokenResponse` (no user)

```json
{
  "accessToken": "...",
  "refreshToken": "...",
  "expiresIn": 3600
}
```

`expiresIn` = access TTL in **seconds**.

### `MeResponse` (`GET auth/me`)

```json
{
  "id": "...",
  "email": "...",
  "name": "...",
  "permissions": ["*"]
}
```

Optional later: `avatar`, `status`.

Login key = **email**. Permissions for UI via **me** (or JWT); API policies via permission claims.

## Model

### `User`

- Email required, unique (normalized)
- `DisplayName` → `me.name`
- `Role` → `Permissions.ByRole`
- `PasswordHash`, `IsActive`, `EntityBase`

### Roles (code map A)

| Role | permissions |
|------|-------------|
| `Admin` | `['*']` |
| `Moderator` | `admin.read`, `clients.manage`, `events.read` |

JWT: `sub`, `email`, `name`, `role`, `permission` claims (+ `sid` for session).

### Refresh

`OperatorRefreshToken` + rotation; `SessionId` / JWT `sid` for sign-out.  
Access **3600s**; refresh **7 days**.

## Seed

| Email | Role | Password |
|-------|------|----------|
| `admin@example.com` | `Admin` | `Qwerty123$` (`Seed:OperatorPassword`) |
| `moderator@example.com` | `Moderator` | same |

## Placement

`Features/Auth`, `Common/Identity`, `Common/Security`, migration/seed, `Program.cs`.

## Note for FE

Current `AuthService` expects `user` on sign-in/refresh — **adapt later**: store tokens from `TokenResponse`, then `GET auth/me` (or read claims). Backend does not return embedded user on token endpoints.

## Success criteria

- Token endpoints return only `accessToken`, `refreshToken`, `expiresIn`
- `GET auth/me` returns id/email/name/permissions
- Refresh single-use; sign-out invalidates session
