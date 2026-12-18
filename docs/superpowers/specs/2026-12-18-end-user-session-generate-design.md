# End-user SSO session and code generation — Design

**Date:** 2026-12-18  
**Status:** approved  
**Supersedes:** the client parts of `2026-12-18-end-user-sign-in-client-code-design.md` (client fields on sign-in). The code table, code rules, and exact redirect matching from that spec stay.

## Intent

Work like OneID: the user signs in once to the SSO, which starts a session. For each client app, a separate call generates an authorization code from that session, with no password. A second app reuses the session, which is what makes it single sign-on.

```mermaid
sequenceDiagram
    autonumber
    actor U as User (browser)
    participant App as Client app
    participant UI as iM.SSO Auth UI
    participant API as iM.SSO API

    App-->>U: Redirect to Auth UI ?client_id&redirect_uri&state
    U->>UI: Open Auth UI
    UI->>API: POST /end-users/generate { clientId, redirectUri, state } (+ cookie if any)
    alt No valid session
        API-->>UI: 401 "Not signed in."
        UI-->>U: Login page
        UI->>API: POST /end-users/sign-in { login, password }
        API-->>UI: 200 profile + Set-Cookie imsso_session
        UI->>API: POST /end-users/generate (again)
    end
    alt Bad client or redirect URI
        API-->>UI: 400 "Invalid client or redirect URI."
    else OK
        API-->>UI: 200 { redirectUrl }
        UI-->>U: Redirect to redirect_uri?code&state
        App->>API: Exchange code (next slice)
    end
```

## API

### `POST /api/end-users/sign-in`

- Request `{ login, password }`. Both are trimmed and must be non-blank, otherwise `400` `{ "error": "Invalid sign-in payload." }`.
- Lookup and checks are unchanged: `NormalizedUserName`, then `NormalizedEmail`; soft-deleted counts as not found; then `inactive`, then `bad_password`.
- Every failure → `401` `{ "error": "Invalid credentials." }`.
- Log row for each attempt by an existing end-user. `ClientId` is always `null`.
- On success:
  - Create an `end_user_sessions` row: hash of a 32-byte base64url token, `ExpiresAt = CreatedAt + 8h`.
  - Set the cookie `imsso_session` with `HttpOnly; Secure; SameSite=Lax; Path=/api/end-users; Expires`.
  - Return `{ id, userName, email, displayName }`.

### `POST /api/end-users/generate`

- Request `{ clientId, redirectUri, state? }`.
  - `clientId`: 1–128 characters after trim.
  - `redirectUri`: 1–2048 characters after trim.
  - `state`: at most 512 characters, not trimmed.
  - Otherwise `400` `{ "error": "Invalid generate payload." }`.
- Session: the cookie is missing or unknown, the session is expired or revoked, or the end-user is inactive or soft-deleted → `401` `{ "error": "Not signed in." }`.
- Client: missing or disabled, or `redirectUri` is not an exact ordinal match of a registered URI → `400` `{ "error": "Invalid client or redirect URI." }`. The caller is already signed in, so hiding the reason protects nothing, and OAuth says to show an error and never redirect in this case.
- Success:
  - Code as before: single-use, 5 minutes, stored only as a hash, along with the client and redirect URI.
  - Return exactly `{ redirectUrl }`: the matched URI with `code`, plus `state` if sent; any existing query is kept.
- Writes no sign-in log row, because the codes table records issuance.

## Table `end_user_sessions`

| Column | Rules |
|--------|-------|
| `Id` | PK |
| `TokenHash` | varchar(128), required, unique |
| `EndUserId` | required FK → `end_users`, `Restrict`, indexed |
| `CreatedAt`, `ExpiresAt` | required |
| `RevokedAt` | nullable |

Plain entity, not `EntityBase`. Migration `AddEndUserSessions`.

## Non-goals

Sign-out, the pending request (`token_id` / `method`), code exchange, PKCE, sliding session renewal, Auth UI wiring, rate limiting.

## Requirements carried to the code-exchange slice

Unchanged from the previous spec: require the client secret; match `client_id` and `redirect_uri` exactly; consume the code in one conditional update; re-check the client and the end-user.
