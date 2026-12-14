# Admin UI — Fuse scaffold (design)

**Date:** 2026-12-14  
**Status:** Approved for implementation  
**Approach:** `fuse-schematics:new` → `src/iM.SSO.Web` (scaffold only)

## Intent

Add the **operator admin** SPA for iM.SSO using [fuse-schematics](https://www.npmjs.com/package/fuse-schematics) (Angular 20 + PrimeNG + Tailwind admin starter). This step only scaffolds a runnable UI shell. No API wiring, no Aspire hosting, no end-user sign-in app.

SSO will eventually have **two UIs**. This step delivers only the admin console; the Auth (end-user sign-in) app is deferred.

## Goals

- Generate Fuse admin starter at `src/iM.SSO.Web`
- Keep Fuse demo/mock authentication as-is
- Document how to run the admin UI from the repo root README
- Leave a clear boundary: Auth UI and API integration are later steps

## Non-goals

- End-user SSO sign-in UI (`iM.SSO.Auth` or similar)
- Calling iM.SSO API (operator login/refresh, clients, events)
- Aspire / AppHost hosting of the Angular app
- CRUD feature modules for Clients / Events / Operators
- Restyling beyond Fuse defaults
- Nested `git init` inside the web app (monorepo already has git)

## Approaches considered

1. **`fuse-schematics:new` into `src/iM.SSO.Web`** (chosen) — full starter in one shot; matches team template  
2. Empty Angular app + `ng add fuse-schematics` — more control; more version-mismatch risk  
3. Hand-copy a Fuse starter — slow; drifts from schematics CRUD patterns  

Long-term two-UI layout options:

| Option | Decision for this step |
|--------|-------------------------|
| Two apps now (admin + auth) | Deferred — Auth later |
| Admin only now | **Chosen** |
| One workspace, two Angular projects | Possible later; not required for scaffold |

## Placement

```
iM.SSO/
├── src/
│   ├── iM.SSO.Api/
│   ├── iM.SSO.AppHost/
│   ├── iM.SSO.ServiceDefaults/
│   └── iM.SSO.Web/          ← Fuse admin (this step)
└── tests/
```

## Scaffold

- Tooling: `fuse-schematics` (+ Angular schematics CLI as required by the package)
- Command shape: `fuse-schematics:new` targeting project name/path that results in `src/iM.SSO.Web`
- If the CLI only creates a sibling folder, generate then move/rename into `src/iM.SSO.Web`
- Do **not** initialize a nested git repository inside the web app
- Keep starter defaults: zoneless Angular 20, PrimeNG, Tailwind, Transloco, mock auth, starter navigation

## Run & verify

```bash
cd src/iM.SSO.Web
npm start
```

Use the port Fuse configures (schematics docs commonly use `4222`). Sign in with Fuse demo/mock credentials and confirm the admin layout loads.

### Success criteria

- `src/iM.SSO.Web` exists with a normal Angular app (`package.json`, `angular.json`, app sources)
- `npm install` / `npm start` succeeds
- Mock sign-in reaches the admin shell
- Root `README.md` documents: admin UI path, how to run, Auth UI = later

## Follow-ups (out of this step)

1. Aspire host for `iM.SSO.Web`
2. Wire operator login/refresh to iM.SSO API (replace mock auth)
3. Second UI for end-user SSO sign-in
4. Domain CRUD screens (clients, events, operators) via Fuse/CRUD schematics as APIs land

## Testing

- Manual: install, start, mock login → admin layout
- No automated FE tests required in this scaffold step
