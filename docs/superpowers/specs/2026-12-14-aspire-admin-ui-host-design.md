# Aspire host for Admin UI — Design

**Date:** 2026-12-14  
**Status:** Approved for implementation  
**Approach:** `AddJavaScriptApp` with `runScriptName: "start"` — launch only, mock auth unchanged

## Intent

Run the Fuse admin SPA (`src/iM.SSO.Web`) from .NET Aspire AppHost so it appears in the Aspire dashboard next to **api** and **postgres**. Auth stays Fuse **devMock** for now. No API URL injection, proxy, or operator login wiring.

## Goals

- Add `Aspire.Hosting.JavaScript` to `iM.SSO.AppHost`
- Register the Angular app with `AddJavaScriptApp("web", "../iM.SSO.Web", runScriptName: "start")`
- Expose an external HTTP endpoint so the dashboard shows a clickable UI URL
- Honor Aspire `PORT` when set; keep default **4222** for standalone `npm start`
- Update root README: Aspire starts admin UI; mock login credentials unchanged

## Non-goals

- Replacing mock auth with iM.SSO operator login/refresh
- Passing API base URL into Angular environments
- Angular proxy to the API
- End-user Auth UI app
- Publish/container production hosting beyond what `AddJavaScriptApp` provides by default

## Approaches considered

1. **`AddJavaScriptApp` + `start`** (chosen) — Aspire 17 JavaScript hosting; matches Fuse `package.json`  
2. **`AddViteApp`** — Aspire Angular samples; Fuse script is `start` / `ng serve`, not Vite-named  
3. **Raw executable / npm** — more manual; loses JS hosting defaults  

## AppHost shape

```csharp
var web = builder.AddJavaScriptApp("web", "../iM.SSO.Web", runScriptName: "start")
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints();
```

- Resource name: `web`
- Path: `../iM.SSO.Web` relative to AppHost project
- Script: `start` → `ng serve` (adjusted only as needed for `PORT`)

## Port behavior

| How you run | Port |
|-------------|------|
| `cd src/iM.SSO.Web && npm start` | **4222** (default) |
| Aspire AppHost | Aspire-assigned `PORT` via endpoint env |

Minimal change to `package.json` `start` (or equivalent) so `ng serve` uses `$PORT` when present, otherwise 4222. No auth or API env changes.

## Placement

| File | Change |
|------|--------|
| `src/iM.SSO.AppHost/iM.SSO.AppHost.csproj` | PackageReference `Aspire.Hosting.JavaScript` (align version with existing 17.0.1 hosting packages) |
| `src/iM.SSO.AppHost/AppHost.cs` | Add `web` JavaScript app + HTTP endpoint |
| `src/iM.SSO.Web/package.json` | PORT-aware `start` only if required |
| `README.md` | Document Aspire starts admin UI; keep mock login notes |

## Success criteria

- `dotnet run --project src/iM.SSO.AppHost` starts **postgres**, **api**, and **web**
- Aspire dashboard shows **web** with a working URL
- Mock login still works: `admin@example.com` / `admin`
- Standalone `npm start` in `src/iM.SSO.Web` still works on 4222
- No API / Identity / operator auth code changes

## Follow-ups (later)

1. Inject API base URL / proxy  
2. Replace mock auth with operator login + refresh  
3. End-user Auth UI app  
