# End-user sign-in — Design

**Date:** 2026-12-18  
**Status:** approved  
**Approach:** One-file slice `Features/EndUsers/SignIn.cs` with public `POST /api/end-users/sign-in`; checks the client; writes `end_user_sign_in_logs` inline; returns the profile, no token

## Intent

A registered end-user can prove who they are with a username or email and a password. Each attempt by an existing end-user is recorded in `end_user_sign_in_logs` with the client and IP.

This is the API step under the later OneID-style page URL:

```
https://<sso>/ru?client_id=renessans_uzedu_uz&token_id=<pending-request>&method=IDPW
```

In this slice the caller sends `clientId` directly. The page will later read it from `client_id`. `token_id` and `method` arrive with the authorize slice, and sign-in will then take `tokenId` instead of `clientId`.

## Goals

- Public `POST /api/end-users/sign-in`
- Sign in with username or email in one `login` field
- Check that `clientId` is a registered, enabled client
- `200` with `id`, `userName`, `email`, `displayName`
- One identical `401` body for every failure
- Log every attempt by an existing end-user
- Integration tests for success, each failure reason, and the no-log cases

## Non-goals

- Auth UI wiring (`iM.SSO.Auth` stays mock)
- Authorize, `token_id`, `method`, redirect, authorization code, or tokens
- Rate limiting or lockout after repeated failures
- Admin CRUD or UI for end-users or sign-in logs
- Changing operator `/api/auth/*`
- A new EF migration (both tables already exist)

## API

`POST /api/end-users/sign-in`  
Tag: `EndUsers`. Anonymous. No JWT.

### Request

JSON, camelCase:

| Field | Rules after trim |
|--------|------------------|
| `clientId` | Required, length 1–128 |
| `login` | Required, non-empty. Username or email |
| `password` | Required, non-empty |

All three fields are trimmed, including `password`. Registration hashed the trimmed password, so sign-in must verify the trimmed password too.

Blank fields or `clientId` longer than 128 → `400` `{ "error": "Invalid sign-in payload." }`. No log row.

### Success — `200`

```json
{
  "id": "...",
  "userName": "pat",
  "email": "pat@example.com",
  "displayName": "Pat"
}
```

The response never includes password, hash, or a token.

### Failure — `401`

Every failure returns the same body:

```json
{ "error": "Invalid credentials." }
```

The caller cannot tell an unknown person, a wrong password, an inactive account, or a bad client apart. The reason is stored only in the log.

## Flow

1. Normalize `login` with trim, then `ToUpperInvariant()`.
2. Find the end-user by `NormalizedUserName`. If none, find by `NormalizedEmail`. Username wins if the value matches one person's username and another person's email.
3. The soft-delete query filter stays on. A soft-deleted end-user counts as not found.
4. Run checks in this order. The first failure stops the flow:

| # | Condition | Response | Log |
|---|-----------|----------|-----|
| 1 | No end-user found | `401` | None |
| 2 | Client not found, disabled (`IsEnabled = false`), or soft-deleted | `401` | `Succeeded = false`, `FailureReason = "unknown_client"` |
| 3 | End-user `IsActive = false` | `401` | `Succeeded = false`, `FailureReason = "inactive"` |
| 4 | Password does not verify with `IPasswordHasher<EndUser>` | `401` | `Succeeded = false`, `FailureReason = "bad_password"` |
| 5 | All checks pass | `200` | `Succeeded = true`, `FailureReason = null` |

Client lookup matches `ApplicationClient.ClientId` exactly against the trimmed `clientId`.

A `PasswordVerificationResult.SuccessRehashNeeded` result counts as success. Rehashing is out of scope.

## Log row

`end_user_sign_in_logs`, one row per attempt by an existing end-user:

- `Id` = new Guid
- `OccurredAt` = `DateTimeOffset.UtcNow`
- `EndUserId` = the found end-user
- `ClientId` = trimmed `clientId` as sent, even when unknown
- `IpAddress` = `HttpContext.Connection.RemoteIpAddress`; IPv4-mapped IPv6 is converted to IPv4. If no address is available, store `unknown`
- `Succeeded`, `FailureReason` as in the flow table

Sign-in does not change `EndUser`. There is no `LastLoginAt`; the latest sign-in is read from the log.

## Files

- New: `src/iM.SSO.Api/Features/EndUsers/SignIn.cs` — `EndUserSignInRequest`, `EndUserSignInValidator`, `EndUserSignInResponse`, `EndUserSignInHandler`, `EndUserSignInEndpoint`
- `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpoints.cs` — map `EndUserSignInEndpoint`
- `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs` — register `EndUserSignInHandler`
- `README.md` — end-user sign-in exists; authorize and tokens do not
- Regenerate `src/iM.SSO.Web/openapi/openapi.json` and the Angular client, as registration did

Type names carry the `EndUser` prefix so they do not clash with operator `SignInRequest` / `SignInHandler` in OpenAPI schemas or DI.

## Tests

Use the existing `AuthWebApplicationFactory` and an anonymous HTTP client. Each test seeds its own end-user and client with unique names, because the in-memory database is shared across the test class.

- Sign in by username → `200`; body has exactly `id`, `userName`, `email`, `displayName`; one log row with `Succeeded = true`, `FailureReason = null`, the sent `clientId`, and a non-empty `IpAddress`
- Sign in by email → `200`
- Password with surrounding spaces → `200`
- Wrong password → `401`; log `bad_password`
- Inactive end-user → `401`; log `inactive`
- Unknown client → `401`; log `unknown_client`
- Disabled client → `401`; log `unknown_client`
- Unknown login → `401`; no log row
- Soft-deleted end-user → `401`; no log row
- Blank `clientId`, `login`, or `password` → `400`; no log row
- Every `401` body equals `{ "error": "Invalid credentials." }`
- Operator `POST /api/auth/sign-in` still succeeds

## Success criteria

- A registered end-user can sign in with username or email through `POST /api/end-users/sign-in`
- Attempts by existing end-users appear in `end_user_sign_in_logs` with client, IP, result, and reason
- Unknown people leave no log row
- Operator and client behavior is unchanged
- Auth UI remains mock; no authorize or token endpoints
