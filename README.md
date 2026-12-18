# iM.SSO

Department Single Sign-On service (One.ID-style), backend-first.

## Run (Aspire)

```bash
dotnet run --project src/iM.SSO.AppHost
```

This starts:

- **api** — `iM.SSO.Api` on `http://localhost:5241`
- **web** — Fuse admin UI (`src/iM.SSO.Web`) on `http://localhost:4222`
- **postgres** / **sso-db** — database (persistent container + data volume, host port **5434**)
- **redis** — HybridCache L2 (`IDistributedCache`); use `ICacheManager` for keys `iM.SSO:{env}:{module}:{entity}:{id}` and tag invalidation (persistent container + data volume, host port **6379**)
- **pgAdmin** — optional DB UI (persistent container, host port **5050**)
- Aspire dashboard — local logs, traces, endpoints

Supported local run for the API is via AppHost (Postgres + Redis connection strings are injected by Aspire).

## Admin UI (Fuse)

Operator admin SPA (Angular).

Also started by Aspire AppHost (resource **web**). Standalone:

```bash
cd src/iM.SSO.Web
npm start
```

- URL: http://localhost:4222 (Aspire and standalone `npm start`)
- Dev mock login: `admin@example.com` / `admin`
- Not wired to iM.SSO.Api yet
- AppHost prepends nvm’s Node `bin` to `PATH` when `npm` isn’t already visible (common when launching from an IDE)

## Auth UI (end-user sign-in)

Lean Angular app for department SSO sign-in. Mock only — not on Aspire yet; not wired to the API.

```bash
cd src/iM.SSO.Auth
npm start
```

- URL: http://localhost:4300
- Mock login: any non-empty username and password → `/home`

## Solution layout

```
iM.SSO.slnx
├── Directory.Build.props
├── src/iM.SSO.Api              # HTTP host, Features
├── src/iM.SSO.Infrastructure   # EF, cache, tokens
├── src/iM.SSO.Shared           # permissions, error keys
├── src/iM.SSO.Migrator         # CI EF migrations
├── src/iM.SSO.AppHost          # Aspire orchestrator (dev)
├── src/iM.SSO.ServiceDefaults  # health, OTEL, resilience
├── src/iM.SSO.Web              # Fuse admin UI (Angular; not in .slnx)
├── src/iM.SSO.Auth             # End-user Auth UI (Angular; not in .slnx)
└── tests/iM.SSO.Api.Tests
```

Auth, EndUsers, Roles, Admins, and Clients use vertical slices with one file per use case. Local AppHost still migrates and seeds. Migrator applies migrations only.

## API docs (Development)

With the API running in Development:

- OpenAPI JSON: `/openapi/v1.json`
- Scalar UI: `/scalar`


## Status

Scaffold + `EntityBase` + operator auth (`/api/auth/*`) + slim queryable helpers.
Manual mapping via EF `Select`. No BaseCrud package (keeps Vertical Slice).

### Operator auth

| | |
|--|--|
| Sign-in | `POST /api/auth/sign-in` `{ email, password }` → `{ accessToken, refreshToken, expiresIn }` |
| Refresh | `POST /api/auth/refresh` `{ refreshToken }` |
| Me | `GET /api/auth/me` (Bearer) → `{ id, email, name, permissions }` |
| Seed | `admin@example.com` / `moderator@example.com` — password `Qwerty123$` (`Seed:OperatorPassword`) |

Admin UI `AuthService` still expects embedded `user` on token responses — adapt FE to call `me` separately (or keep `devMock` until then).

### Admin clients

- `/api/admin/clients` — operator CRUD (archive, repair, rotate-secret); client secret returned once on create/rotate only (stored hashed). No OAuth authorization-server protocol yet.

### End-users

- Tables `end_users` and `end_user_sign_in_logs` exist. No seed. `POST /api/end-users/register` creates an end-user.
- Flow (OneID-style): the user signs in once, which starts an SSO session. Then, for each client app, `generate` issues a code using that session, with no password.
- `POST /api/end-users/sign-in` `{ login, password }` → `{ id, userName, email, displayName }` and sets the cookie `imsso_session` (HttpOnly, Secure, SameSite=Lax, path `/api/end-users`, 8 hours; only its hash is stored in `end_user_sessions`). `login` is username or email. Invalid payload → `400` `{ "error": "Invalid sign-in payload." }`. Every failure → `401` `{ "error": "Invalid credentials." }`. Each attempt by an existing end-user writes `end_user_sign_in_logs` (`inactive`, `bad_password`, or success).
- `POST /api/end-users/generate` `{ clientId, redirectUri, state? }` + session cookie → `{ redirectUrl }` = the registered redirect URI with `code` (single-use, 5 minutes, stored only as a hash in `end_user_authorization_codes`) and `state` if sent. No session, or the session is expired or revoked, or the user is inactive or deleted → `401` `{ "error": "Not signed in." }`. Unknown or disabled client, or a `redirectUri` that isn't an exact registered match → `400` `{ "error": "Invalid client or redirect URI." }`. Invalid payload → `400` `{ "error": "Invalid generate payload." }`.
- The Auth UI calling the API from another origin must send credentials (`withCredentials`). The cookie is `Secure`: in local dev over `http://localhost`, use Chrome or Firefox (Safari drops it) and keep the UI and API on the same scheme. No rate limiting or lockout yet.
- Sign-out, the pending request (`token_id` / `method`), code exchange for tokens, and PKCE are not implemented yet. Operators stay on `/api/auth/*`. Auth UI remains mock.

### Queryable usage (VSA)

PrimeNG-style filters on `QueryRequest.Filters` (`field → { value, matchMode }`), then sort → project → page:

```csharp
var result = await db.Users
    .AsNoTracking()
    .ApplyFilters(request)
    .ApplySort(request)
    .Select(u => new UserListItem(u.Id, u.UserName, u.DisplayName))
    .ToPagedResultAsync(request, ct);
```

`matchMode` is `FilterMatchMode` (`Equals`, `NotEquals`, `Contains`, `StartsWith`, `EndsWith`, `Gt`/`Gte`/`Lt`/`Lte`, `IsNull`/`IsNotNull`; JSON camelCase). Unknown field is ignored.

