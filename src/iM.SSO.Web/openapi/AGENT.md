# OpenAPI contract for FE / agents

This folder is the **source of truth** for the admin API surface that the Angular app and coding agents should follow.

## Files

| File | Purpose |
|------|---------|
| `openapi.json` | Full OpenAPI 3.1 document (paths, schemas, operationIds, tags) |
| `../src/app/api/generated/` | Orval-generated Angular `HttpClient` services + models |

## Regenerate

```bash
cd src/iM.SSO.Web
npm run api:generate
```

Under Aspire:

1. **Automatic** — npm **`prestart`** runs `api:generate` when **web** starts (`npm run start`, after install)
2. **Manual** — dashboard resource **`api-generate`** (explicit start) regenerates without restarting web

## How agents should use this

1. Read `openapi.json` (or Scalar at `http://localhost:5241/scalar` when the API is up).
2. Prefer generated clients under `src/app/api/generated/` instead of hand-written URLs.
3. Match DTO field names to `components.schemas` (camelCase JSON).
4. Auth: tokens from `POST /api/auth/sign-in` (etc.); profile from `GET /api/auth/me`.

## Enriching docs on the API

Add human/agent descriptions on endpoints in C#:

```csharp
group.MapPost("/sign-in", SignInAsync)
    .WithName("SignIn")
    .WithSummary("Operator email/password sign-in")
    .WithDescription("Returns access + refresh tokens only. Call Me for profile/permissions.")
    .Produces<TokenResponse>();
```

Then re-run `npm run api:generate` so descriptions land in `openapi.json` for Orval and agents.
