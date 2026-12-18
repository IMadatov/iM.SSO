# End-user sign-in with optional client and authorization code — Design

**Date:** 2026-12-18  
**Status:** approved  
**Supersedes (in part):** `2026-12-18-end-user-sign-in-design.md` — `clientId` is no longer required  
**Approach:** Extend the existing one-file slice `Features/EndUsers/SignIn.cs`; add one entity and one migration

> **Superseded 2026-12-18** by `2026-12-18-end-user-session-generate-design.md`: sign-in takes only `{ login, password }` and starts an SSO session; `POST /api/end-users/generate` issues the code from that session. The code table, code rules, and exact redirect matching below still apply; the request/response sections are historical.

## Intent

An end-user can sign in to the SSO itself without any client. When the user arrives from a client application, the same sign-in also checks the client and its redirect URI, issues a short-lived authorization code, and returns the URL to send the browser back to.

Exchanging the code for tokens is the next slice.

## Goals

- `clientId` becomes optional on `POST /api/end-users/sign-in`
- Without a client: same profile response as today
- With a client: validate `clientId` and `redirectUri`, issue a single-use 5-minute code, return `redirectUrl` with `code` and optional `state`
- Codes stored only as a SHA-256 hash in a new `end_user_authorization_codes` table
- Sign-in logs allow a null `ClientId`

## Non-goals

- Code exchange / token endpoint (next slice)
- OneID `token_id` and `method` parameters
- PKCE
- SSO session cookie
- Auth UI wiring (`iM.SSO.Auth` stays mock)
- Rate limiting or lockout
- Changing operator `/api/auth/*`

## API

`POST /api/end-users/sign-in`  
Tag: `EndUsers`. Anonymous. No JWT.

### Request

JSON, camelCase:

| Field | Rules |
|-------|-------|
| `login` | Required, non-empty after trim. Username or email |
| `password` | Required, non-empty after trim. Trimmed before verifying, as registration hashed it |
| `clientId` | Optional. Trimmed. Blank counts as not sent. Max 128 |
| `redirectUri` | Optional. Trimmed. Blank counts as not sent. Max 2048 |
| `state` | Optional. Opaque, **not** trimmed. Empty counts as not sent. Max 512 |

Cross-field rules:

- `clientId` and `redirectUri` are sent together or not at all
- `state` is only allowed when `clientId` is sent

Any rule failure → `400` `{ "error": "Invalid sign-in payload." }`. No log row, no code.

### Success without client — `200`

```json
{ "id": "...", "userName": "pat", "email": "pat@example.com", "displayName": "Pat" }
```

Exactly these four fields. `redirectUrl` is omitted, not `null`.

### Success with client — `200`

```json
{
  "id": "...",
  "userName": "pat",
  "email": "pat@example.com",
  "displayName": "Pat",
  "redirectUrl": "https://app.example.com/callback?code=<code>&state=<state>"
}
```

`redirectUrl` is the matched registered redirect URI with `code` appended, then `state` if sent. Any query string already in the registered URI is kept. Values are URL-encoded.

### Failure — `401`

Every failure returns exactly `{ "error": "Invalid credentials." }`. We never redirect to an unregistered URI. The reason is stored only in the log.

## Flow

1. Normalize `login` with trim, then `ToUpperInvariant()`. Match `NormalizedUserName` first, then `NormalizedEmail`. Soft-deleted end-users count as not found.
2. Checks in order; the first failure stops the flow:

| # | Condition | Applies | Log `FailureReason` |
|---|-----------|---------|---------------------|
| 1 | No end-user found | always | none (no row) |
| 2 | Client missing, disabled, or soft-deleted | with client | `unknown_client` |
| 3 | `redirectUri` not an exact (ordinal) match of one of the client's `RedirectUris` | with client | `invalid_redirect_uri` |
| 4 | End-user `IsActive = false` | always | `inactive` |
| 5 | Password fails `IPasswordHasher<EndUser>` | always | `bad_password` |
| 6 | All pass | always | `null`, `Succeeded = true` |

`SuccessRehashNeeded` counts as success; no rehash.

3. On success with a client, create the authorization code and save it in the same `SaveChanges` as the log row.

## Authorization code

- Value: 32 bytes from `RandomNumberGenerator`, base64url without padding (43 characters). Returned only inside `redirectUrl`
- Stored: `TokenHasher.Hash(code)` (SHA-256, lower-case hex) — the raw code is never stored
- Lifetime: 5 minutes from creation
- Single use: `ConsumedAt` stays `null` until the exchange slice consumes it

### Table `end_user_authorization_codes`

| Column | Type | Rules |
|--------|------|-------|
| `Id` | uuid | PK |
| `CodeHash` | varchar(128) | required, unique |
| `EndUserId` | uuid | required, FK → `end_users`, `Restrict`, indexed |
| `ClientId` | varchar(128) | required; the trimmed `clientId` |
| `RedirectUri` | varchar(2048) | required; the matched URI |
| `CreatedAt` | timestamptz | required |
| `ExpiresAt` | timestamptz | required; `CreatedAt + 5 min` |
| `ConsumedAt` | timestamptz | nullable |

Plain entity (no `EntityBase`, no soft delete, no audit columns), like `EndUserSignInLog`.

## Log row changes

`end_user_sign_in_logs.ClientId` becomes nullable. Without a client it is `null`. With a client it is the trimmed `clientId` as sent, even when unknown. Everything else is unchanged.

## Files

- `src/iM.SSO.Infrastructure/Persistence/Entities/EndUserAuthorizationCode.cs` — new entity
- `src/iM.SSO.Infrastructure/Persistence/Configurations/EndUserAuthorizationCodeConfiguration.cs` — new
- `src/iM.SSO.Infrastructure/Persistence/Entities/EndUserSignInLog.cs` — `ClientId` becomes `string?`
- `src/iM.SSO.Infrastructure/Persistence/Configurations/EndUserSignInLogConfiguration.cs` — drop `IsRequired` on `ClientId`
- `src/iM.SSO.Infrastructure/Persistence/AppDbContext.cs` — `DbSet<EndUserAuthorizationCode>`
- `src/iM.SSO.Infrastructure/Security/TokenHasher.cs` — `GenerateAuthorizationCode()`
- `src/iM.SSO.Infrastructure/Persistence/Migrations/<ts>_AddEndUserAuthorizationCodes.cs` — generated
- `src/iM.SSO.Api/Features/EndUsers/SignIn.cs` — optional client, redirect check, code, `redirectUrl`
- Tests, `README.md`, regenerated `openapi.json` and Angular client

## Tests

- Model: code table name, unique `CodeHash`, required restrict FK to `EndUser`, column lengths; log `ClientId` nullable and saves as `null`
- Migrator smoke test lists the new migration
- Without client: `200` with exactly four fields; one success log with `ClientId = null`; wrong password logs `bad_password` with `ClientId = null`
- With client: `200` with `redirectUrl` starting with the registered URI, containing `code` and `state`; one code row whose hash equals `TokenHasher.Hash(code)`, expiring about 5 minutes after creation, `ConsumedAt = null`, matching end-user, client, and redirect URI
- Registered URI with an existing query keeps it
- No `state` → no `state` in `redirectUrl`
- Mismatched `redirectUri` → `401`, log `invalid_redirect_uri`, no code
- Unknown or disabled client, inactive, bad password with client → `401`, no code
- `400` for: blank login or password, `clientId` without `redirectUri`, `redirectUri` without `clientId`, `state` without `clientId`, `clientId` > 128, `redirectUri` > 2048, `state` > 512
- Operator sign-in unchanged

## Requirements carried to the code-exchange slice

The code goes back in the JSON body to whoever knew the password, and there is no PKCE yet, so the exchange must:

- Require the client secret
- Match `client_id` and `redirect_uri` exactly against the stored code row
- Consume the code in one conditional update (`ConsumedAt IS NULL AND ExpiresAt > now`)
- Re-check that the client is still enabled and the end-user is still active and not soft-deleted
- Load codes directly, not through the end-user navigation (the soft-delete filter hides deleted users)

Later, as nullable columns: PKCE challenge, scope, nonce. Also consider: cleanup of expired codes, rejecting registered redirect URIs that already carry `code`/`state`, and restricting plain `http://` redirect URIs to localhost.

## Success criteria

- End-users can sign in with no client
- Sign-in from a client returns a redirect URL carrying a single-use, 5-minute code that is stored only as a hash
- Unregistered redirect URIs never receive a code
- Operator behavior unchanged; Auth UI still mock
