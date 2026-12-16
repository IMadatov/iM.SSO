# End-user tables — Design

**Date:** 2026-12-16  
**Status:** approved  
**Approach:** Separate `EndUser : EntityBase` (`end_users`) from operator `users`; append-only `EndUserSignInLog` (`end_user_sign_in_logs`) with required FK to `end_users`; no seed; no sign-in or registration in this slice

## Intent

Department end-users are a new identity, distinct from admin-console operators. This slice adds only the two tables the later sign-in flow will use. The end-user registers their own account in a later slice; both tables start empty.

Later (out of this slice): if no account exists, the person creates one, then is sent back into the original authorize request so the external-service flow can continue. Sign-in logs are written only for people who already exist in `end_users`.

## Goals

- `EndUser` entity + `end_users` table
- `EndUserSignInLog` entity + `end_user_sign_in_logs` table
- One EF migration
- Register `IPasswordHasher<EndUser>`
- Tests for empty tables, username/email uniqueness, and required log FK

## Non-goals

- Seed end-user
- End-user registration, sign-in, authorize, token, userinfo, or redirect
- Writing log rows from HTTP
- Admin CRUD or UI for end-users or logs
- Auth UI wiring or a sample relying-party app
- Changing operator `users`, `LastLoginAt`, or `/api/auth/*`
- `LastLoginAt` on `EndUser` (latest sign-in is read from the log later)

## Data model

### `EndUser : EntityBase` → `end_users`

Same identity shape as operators, separate table. No roles or permissions.

| Field | Notes |
|--------|--------|
| `Id` | `Guid` |
| `UserName` | Required, max 128 |
| `NormalizedUserName` | Required, max 128, unique across **all** rows including soft-deleted |
| `Email` | Required, max 256 |
| `NormalizedEmail` | Required, max 256, unique across **all** rows including soft-deleted |
| `PasswordHash` | Required, max 512; `IPasswordHasher<EndUser>`; never returned by a future API |
| `DisplayName` | Required, max 256 |
| `IsActive` | Required; disable without deleting |
| `EntityBase` | `CreatedAt`, `UpdatedAt`, `CreatedBy`, `UpdatedBy`, `IsDeleted`, `DeletedAt` |

Normalization matches operators: trim, then `ToUpperInvariant()` for the unique columns.

Soft-delete query filter applies, same as other `EntityBase` entities.

### `EndUserSignInLog` → `end_user_sign_in_logs`

Append-only. Does **not** inherit `EntityBase` (no soft-delete, no audit strings). Empty after migrate.

| Field | Notes |
|--------|--------|
| `Id` | `Guid` |
| `OccurredAt` | `DateTimeOffset`, required |
| `EndUserId` | Required **FK → `end_users.Id`**. Every log row belongs to an existing end-user. `ON DELETE RESTRICT` so a hard delete cannot orphan or drop history. Soft-delete of the end-user does not clear the FK. |
| `ClientId` | Required string, max 128. The `clientId` as sent by the service. **Not** a FK — unknown services still log. |
| `IpAddress` | Required string, max 45 (IPv6 text) |
| `Succeeded` | Required bool |
| `FailureReason` | Null when `Succeeded` is true. Required short code/text when false (bad password, inactive, unknown client — exact codes belong to the sign-in slice). Max 64. |

Indexes: `EndUserId`, `OccurredAt`.

The log does **not** store the typed username. If the person is not in `end_users`, no log row is written. Failed attempts for an existing end-user still log with `Succeeded = false` and `FailureReason`.

## Startup

- `AppDbContext` exposes `EndUsers` and `EndUserSignInLogs`
- `OperatorDbInitializer` still migrates, still seeds operators only when `users` is empty
- Initializer does **not** insert end-users or log rows
- After migrate, both new tables are empty

## Tests

Use the existing `AuthWebApplicationFactory` / in-memory host style.

- After host start: `end_users` count 0; `end_user_sign_in_logs` count 0
- EF model: unique indexes on `EndUser.NormalizedUserName` and `EndUser.NormalizedEmail` with no soft-delete filter
- Persist a log with required `EndUserId` pointing at an inserted `EndUser`
- EF model: `EndUserId` is required; FK delete behavior is Restrict

No HTTP sign-in tests in this slice.

## Success criteria

- Migration creates `end_users` and `end_user_sign_in_logs`
- API starts with both tables empty
- Operators and clients behavior unchanged
- No new public endpoints
- README status can note the tables exist and that end-user sign-in is not implemented yet

## Later flow (not this slice)

1. External service sends the browser to iM.SSO with `clientId` and a registered redirect URI
2. Person signs in, or registers if they have no account, then continues the same authorize request
3. Each attempt by an existing end-user writes `end_user_sign_in_logs` with client and IP. Unknown people are not logged.
4. Code is returned to the registered redirect URI; the service exchanges it with the client secret
