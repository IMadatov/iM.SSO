# End-user registration — Design

**Date:** 2026-12-17  
**Status:** approved  
**Approach:** Thin `EndUsersEndpointGroup` with public `POST /api/end-users/register`; inline validation; `IPasswordHasher<EndUser>`; no Auth UI, sign-in, or tokens in this slice

## Intent

A department end-user can create their own account. `end_users` starts empty, and the person registers themselves. Operators stay on `/api/auth/*`. `iM.SSO.Auth` stays mock. Sign-in, authorize, and redirect wait for a later slice.

## Goals

- Public `POST /api/end-users/register`
- Insert one `EndUser` row with a hashed password
- `201` with id, username, email, and display name
- `400` on invalid input; `409` naming the colliding field
- Integration tests for success, validation, uniqueness (including soft-deleted rows)
- README notes that registration exists and sign-in does not

## Non-goals

- Auth UI wiring, sign-in, authorize, token, userinfo, or redirect
- Writing `end_user_sign_in_logs`
- Rate limiting, email confirmation, or password reset
- Admin CRUD or UI for end-users
- Changing operator `users` or `/api/auth/*`
- A new EF migration (tables already exist)
- Seeding an end-user

## API

`POST /api/end-users/register`  
Tag: `EndUsers`. Anonymous. No JWT.

### Request

JSON, camelCase:

| Field | Rules after trim |
|--------|------------------|
| `userName` | Required, length 3–128. No extra character-set rule |
| `email` | Required, length 1–256, no spaces, exactly one `@`, non-empty local part and domain. A dot in the domain is not required |
| `password` | Required, length 8–200 (same cap operators already use). No other complexity rules |
| `displayName` | Required, length 1–256 |

All string fields are trimmed before validation. Normalization for uniqueness is trim, then `ToUpperInvariant()`, matching the table slice.

### Success — `201`

```json
{
  "id": "...",
  "userName": "pat",
  "email": "pat@example.com",
  "displayName": "Pat"
}
```

The response never includes password, hash, or a token.

### Errors

| Status | Body | When |
|--------|------|------|
| `400` | `{ "error": "..." }` | Any validation rule fails |
| `409` | `{ "error": "...", "field": "userName" }` | Username already taken |
| `409` | `{ "error": "...", "field": "email" }` | Email already taken |

Uniqueness checks use `IgnoreQueryFilters`, because unique indexes on `NormalizedUserName` and `NormalizedEmail` cover every row, including soft-deleted rows. If both username and email collide, report `userName` first.

If two identical registers pass those checks at the same time, the unique index can still reject the insert. That unique-violation failure also returns the same `409` bodies. Map the failed index to `userName` or `email`; if the index is unknown, re-query and apply the same username-first rule. Do not return `500` for this race.

## Persist

New `EndUser`:

- `Id` = new Guid
- Trimmed `UserName`, `Email`, `DisplayName` and their normalized forms
- `PasswordHash` from `IPasswordHasher<EndUser>`
- `IsActive` = `true`
- `CreatedAt` / `UpdatedAt` set; `CreatedBy` / `UpdatedBy` stay null (no operator)

Registration does **not** write `end_user_sign_in_logs`. Creating an account is not a sign-in.

## Files

- `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpointGroup.cs` — maps the endpoint; discovered by existing `MapEndpointGroups`
- `src/iM.SSO.Api/Features/EndUsers/EndUserDtos.cs` — request and `201` response
- `README.md` — registration exists; sign-in still does not
- OpenAPI / Scalar pick up the new endpoint from the mapped route

`IPasswordHasher<EndUser>` is already registered. No schema change.

## Tests

Use the existing `AuthWebApplicationFactory` and an anonymous HTTP client.

- Valid body → `201`; row exists; stored password is a hash, not the plaintext
- Response properties are only `id`, `userName`, `email`, `displayName`
- Username shorter than 3, email that is not an email, password shorter than 8, empty display name → `400`
- Duplicate username → `409` with `field` = `userName`
- Duplicate email → `409` with `field` = `email`
- Soft-deleted username or email still → `409`
- Operator `POST /api/auth/sign-in` still succeeds
- After a successful register, `end_user_sign_in_logs` is still empty

## Success criteria

- A caller can register with `POST /api/end-users/register`
- A second register with the same username or email is rejected
- Existing operator and client behavior is unchanged
- Auth UI remains mock; no new sign-in endpoints
