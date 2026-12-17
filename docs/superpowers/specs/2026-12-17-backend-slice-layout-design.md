# Backend slice layout — Design

**Date:** 2026-12-17  
**Status:** approved  
**Approach:** Phased match to the guider Maktab layout. Split `Api` / `Infrastructure` / `Shared`, add `Migrator`, convert Auth to full slices first. Admin and EndUsers keep `*EndpointGroup` files until follow-up passes.

## Intent

iM.SSO should follow the same backend shape as the guider project: vertical slices under `Features/`, a thin HTTP host, persistence and services in Infrastructure, and shared contracts in Shared. The first delivery proves that shape with Auth. Existing HTTP routes, JSON fields, status codes, OpenAPI operation names, Aspire ports, and admin UI clients stay the contract.

## Goals

- Add `Directory.Build.props` and the new backend projects
- Move persistence, cache, and security services out of `iM.SSO.Api`
- Add `iM.SSO.Migrator` for CI/deploy migrations
- Keep local Aspire/dev auto-migrate and seed
- Convert `/api/auth/*` to `Endpoint` + `Handler` + `Request`/`Response` + `Validator` folders
- Keep Admin and EndUsers compiling on the new projects without rewriting their endpoints yet
- Keep existing API tests green
- Update README solution layout

## Non-goals

- Worker, Hangfire, ffmpeg, MinIO, SignalR, ERP, Keycloak
- Moving Aspire to `aspire/`
- A second CI solution file
- Converting Admin or EndUsers to slices in this pass
- Changing public HTTP contracts, including turning Auth blank-credential `401` into `400`
- Replacing `{ "error": "..." }` bodies with ProblemDetails
- MediatR / `IRequest` / per-handler interfaces
- Wiring `iM.SSO.Auth` or changing Angular apps
- New EF schema or migrations unless the project move requires a namespace-only snapshot update

## Decisions already made

| Topic | Decision |
|--------|----------|
| Sequence | Foundation + Auth template, then later Admin, then EndUsers |
| Slice style | Full folders: `CreateXEndpoint.cs`, `CreateXHandler.cs`, `CreateXRequest.cs`, `CreateXValidator.cs` |
| Handler DI | Endpoint injects the concrete handler class |
| Migrations | Migrator for CI; API still migrates and seeds locally |
| Errors this pass | Keep current status codes and bodies |

## Target layout

```
iM.SSO.slnx
Directory.Build.props
src/
  iM.SSO.Api/
  iM.SSO.Infrastructure/
  iM.SSO.Shared/
  iM.SSO.Migrator/
  iM.SSO.AppHost/             # unchanged location
  iM.SSO.ServiceDefaults/     # unchanged
  iM.SSO.Web/                 # unchanged
  iM.SSO.Auth/                # unchanged
tests/
  iM.SSO.Api.Tests/
```

`iM.SSO.slnx` adds Infrastructure, Shared, and Migrator. AppHost still launches `src/iM.SSO.Api/iM.SSO.Api.csproj` on port 5241.

### Project references

- `iM.SSO.Shared` — no project references
- `iM.SSO.Infrastructure` → `Shared`
- `iM.SSO.Api` → `Infrastructure`, `Shared`, `ServiceDefaults`
- `iM.SSO.Migrator` → `Infrastructure`
- `tests/iM.SSO.Api.Tests` → `Api` and `Infrastructure` (entities and `AppDbContext` are no longer in the Api assembly)

### `Directory.Build.props`

Shared settings for the .NET projects:

- `TargetFramework` `net10.0`
- `Nullable` enable
- `ImplicitUsings` enable

`TreatWarningsAsErrors` is enabled if the solution builds with zero warnings after the move. If existing warnings remain, leave that flag off in this pass and list the leftover warnings. Do not hide warnings with global suppressions just to turn the flag on.

## What moves where

### `iM.SSO.Shared`

- `Permissions`, `SystemRoles`
- `AppException`, `ErrorKeys` as the future error-key home

`ErrorKeys` may start with the keys Auth/Admin/EndUsers already imply. Existing endpoints do not have to throw `AppException` in this pass.

### `iM.SSO.Infrastructure`

From today’s `iM.SSO.Api/Common`:

- Persistence: `AppDbContext`, factory, entities, configurations, interceptors, migrations, `OperatorDbInitializer`
- Caching: `ICacheManager`, `CacheManager`
- Security: `IOperatorTokenService`, `OperatorTokenService`, token hasher/pair result, client ID/secret generators
- Identity data service: `IPermissionResolver`, `PermissionResolver`

Infrastructure exposes `AddInfrastructure(IConfiguration)` or equivalent for DbContext-related services that do not need the HTTP pipeline. JWT authentication stays in Api.

`OperatorDbInitializer` still migrates relational databases, `EnsureCreated` for in-memory tests, and seeds operators when `Users` is empty. Api `Program.cs` still calls it at startup.

### `iM.SSO.Api`

Stays in Api:

- `Program.cs`, appsettings, launchSettings
- JWT, CORS, OpenAPI, Scalar
- `AuthorizationPolicies`, `JwtOptions`
- `IEndpointGroup` discovery
- Queryable helpers (`TableQueryRequest` and friends), because Admin still uses them and they are HTTP table contracts
- `Features/Admin/*EndpointGroup.cs` and `Features/EndUsers/EndUsersEndpointGroup.cs`, updated to the new namespaces
- New Auth slice folders
- `Auth/CurrentUserAccessor` for the current operator id used by `Me`
- `Extensions/` for DI and pipeline
- `Infrastructure/ValidationEndpointFilter.cs` (HTTP filter, not the Infrastructure project)

Empty `Common/Behaviors` goes away.

### `iM.SSO.Migrator`

Console host. Reads the same connection configuration the API uses, calls `Database.Migrate()`, exits `0` on success and non-zero on failure. It does **not** seed users. Seeding stays on API startup for local/dev/tests.

## Auth template

```
src/iM.SSO.Api/Features/Auth/
  AuthEndpoints.cs
  AuthMappings.cs
  SignIn/
    SignInEndpoint.cs
    SignInHandler.cs
    SignInRequest.cs
    SignInValidator.cs
  Refresh/
    RefreshEndpoint.cs
    RefreshHandler.cs
    RefreshRequest.cs
    RefreshValidator.cs
  SignInWithToken/
    SignInWithTokenEndpoint.cs
    SignInWithTokenHandler.cs
    SignInWithTokenRequest.cs
    SignInWithTokenValidator.cs
  SignOut/
    SignOutEndpoint.cs
    SignOutHandler.cs
    SignOutResponse.cs
  Me/
    MeEndpoint.cs
    MeHandler.cs
    MeResponse.cs
  ForgotPassword/
    ForgotPasswordEndpoint.cs
    ForgotPasswordHandler.cs
    ForgotPasswordRequest.cs
    ForgotPasswordValidator.cs
  ResetPassword/
    ResetPasswordEndpoint.cs
    ResetPasswordHandler.cs
    ResetPasswordRequest.cs
    ResetPasswordValidator.cs
```

`AuthMappings.cs` holds shared `TokenResponse`. `AuthDtos.cs` and `AuthEndpointGroup.cs` are removed after the slices exist.

`AuthEndpoints` implements `IEndpointGroup` with a parameterless constructor, because current discovery uses `Activator.CreateInstance`. It maps `/api/auth`, tag `OperatorAuth`, and calls each slice’s map method. Slice endpoints keep the current `WithName`, summary, description, authorization, and `Produces` metadata.

Handlers are scoped. Endpoints inject the concrete handler. No `ISignInHandler`.

### Request flow

```
HTTP
  → SignInEndpoint
  → ValidationEndpointFilter
  → SignInHandler
  → AppDbContext / IPasswordHasher<User> / IOperatorTokenService
  → TokenResponse
```

Endpoint responsibilities: bind HTTP, call the handler, return the same `IResult` as today.

Handler responsibilities: current business logic from `AuthEndpointGroup`.

| Operation | Current contract that must not change |
|-----------|----------------------------------------|
| `POST /api/auth/sign-in` | `{ email, password }` → `{ accessToken, refreshToken, expiresIn }`. Blank fields, unknown user, inactive user, bad password → `401` |
| `POST /api/auth/refresh` | Invalid/expired/revoked refresh → `401` |
| `POST /api/auth/sign-in-with-token` | Invalid token → `401` |
| `POST /api/auth/sign-out` | AllowAnonymous. Missing/invalid bearer → `401`. Success → `{ success: true }` |
| `GET /api/auth/me` | Requires auth. Returns id, email, name, permissions. Bad/inactive user → `401` |
| `POST /api/auth/forgot-password` | Always `200` |
| `POST /api/auth/reset-password` | `501` |

OpenAPI tag stays `OperatorAuth` so Orval keeps `OperatorAuthService`.

## Validation

- Add FluentValidation
- Add `ValidationEndpointFilter`
- Each Auth body request gets a validator
- Converted Auth routes attach the filter
- Validators may reject malformed bodies only when that does not change a documented status code
- Blank sign-in email/password remains `401`. The SignIn validator must not turn that case into `400`
- `POST /api/auth/forgot-password` stays `200` for any body, including empty email
- `POST /api/auth/reset-password` stays `501` for any body. Its validator must not turn that call into `400`
- Admin and EndUsers keep inline checks in this pass

## Errors

Keep:

- Auth `401` with empty body
- Admin `400` `{ "error": "..." }`
- Missing rows `404`
- End-user `409` `{ "error": "...", "field": "..." }`

Do not switch existing endpoints to ProblemDetails in this pass.

## Tests

Existing HTTP tests stay the safety net:

- Auth, clients, roles, end-user registration/tables
- Same status codes and JSON assertions

Updates allowed:

- Namespaces after the project split
- Test project reference to Infrastructure
- `AuthWebApplicationFactory` still swaps in-memory EF and memory cache

Add:

- Migrator project builds
- A focused test that Migrator migrate path is wired (build + host can resolve `AppDbContext`). Do not require a live Postgres in unit/integration tests that currently use in-memory

Success: `dotnet test` on `iM.SSO.slnx` passes, and Api still serves the current OpenAPI document for existing operations.

## Follow-up (not this pass)

1. Convert Admin (`Admins`, `Clients`, `Roles`) to the Auth folder pattern
2. Convert EndUsers the same way
3. After those slices exist, Admin/EndUsers may adopt FluentValidation if status codes stay the same
4. Worker only if SSO later needs background jobs

## Success criteria

- Solution layout matches the target tree above
- Auth lives in per-use-case folders and follows Endpoint → validation filter → Handler → Infrastructure
- Admin and EndUsers still work through `*EndpointGroup`
- Local AppHost still migrates/seeds and serves the API on 5241
- Migrator applies migrations and does not seed
- Existing API tests pass
- README documents the new projects
