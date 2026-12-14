# iM.SSO

Department Single Sign-On service (One.ID-style), backend-first.

## Run (Aspire)

```bash
dotnet run --project src/iM.SSO.AppHost
```

This starts:

- **api** — `iM.SSO.Api`
- **postgres** / **sso-db** — database for later EF features
- **pgAdmin** — optional DB UI
- Aspire dashboard — local logs, traces, endpoints

## Admin UI (Fuse)

Operator admin SPA (Angular). End-user SSO sign-in UI is a separate app later.

```bash
cd src/iM.SSO.Web
npm start
```

- URL: http://localhost:4222
- Dev mock login: `admin@example.com` / `admin`
- Not hosted by Aspire yet; not wired to iM.SSO.Api yet

## Solution layout

```
iM.SSO.slnx
├── src/iM.SSO.AppHost          # Aspire orchestrator (dev)
├── src/iM.SSO.ServiceDefaults  # health, OTEL, resilience
├── src/iM.SSO.Api              # API host
├── src/iM.SSO.Web              # Fuse admin UI (Angular; not in .slnx)
└── tests/iM.SSO.Api.Tests
```

## API docs (Development)

With the API running in Development:

- OpenAPI JSON: `/openapi/v1.json`
- Scalar UI: `/scalar`

## Status

Scaffold only. Features not added yet — next steps on request.
