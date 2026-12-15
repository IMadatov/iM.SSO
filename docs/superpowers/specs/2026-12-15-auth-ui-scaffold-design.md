# Auth UI — Minimal Angular scaffold (design)

**Date:** 2026-12-15  
**Status:** Approved for implementation  
**Approach:** `ng new` standalone Angular 20 → `src/iM.SSO.Auth` (scaffold + mock sign-in only)

## Intent

Add the **end-user SSO sign-in** SPA as a second frontend, separate from the Fuse admin console (`src/iM.SSO.Web`). This step only scaffolds a lean Angular app with a mock sign-in flow. No Aspire hosting, no OAuth/API wiring.

## Goals

- Create `src/iM.SSO.Auth` with Angular 20 standalone + routing + SCSS
- Default route: sign-in form; mock submit → simple post-login placeholder
- Dev server on port **4300**
- Document in root README (Auth vs admin; Aspire/API later)

## Non-goals

- Fuse / PrimeNG / admin layout or CRUD
- Aspire AppHost registration
- Real OAuth authorize/token/userinfo or operator login APIs
- Consent, MFA, EDS, Mobile-ID, client redirect URI handling
- Nested `git init` inside the Auth app

## Approaches considered

1. **`ng new` minimal Angular 20** (chosen) — lean public sign-in surface  
2. Full Fuse starter again — heavy admin chrome for a sign-in page  
3. Fuse auth pages copied into a thin app — more coupling to admin template  

Scaffold first-slice options:

| Option | Decision |
|--------|----------|
| Scaffold only | **Chosen** |
| Scaffold + Aspire | Deferred |
| Scaffold + real API login | Deferred (API not ready) |

## Placement

```
iM.SSO/
├── src/
│   ├── iM.SSO.Api/
│   ├── iM.SSO.AppHost/     # unchanged (no Auth resource yet)
│   ├── iM.SSO.Web/         # Fuse admin
│   └── iM.SSO.Auth/        # end-user sign-in (this step)
└── tests/
```

## App shape

- Angular CLI `ng new` with: standalone, routing, SCSS, `--skip-git`
- Package/folder name normalized to `src/iM.SSO.Auth`; npm `name`: `im-sso-auth`
- Routes:
  - `/sign-in` (default redirect from `/`) — username + password form
  - `/home` — placeholder after mock success (“Signed in (mock)”)
- Mock auth: accept any non-empty username and password; no backend call; store a trivial in-memory/session flag only for routing the placeholder (no real tokens)
- Port **4300** in `angular.json` serve options (and/or `ng serve --port 4300`)

## Run & verify

```bash
cd src/iM.SSO.Auth
npm start
```

Open http://localhost:4300 → sign in with any non-empty credentials → see mock home.

### Success criteria

- `src/iM.SSO.Auth` exists with `package.json`, `angular.json`, app sources
- `npm install` / `npm start` succeeds on port 4300
- Mock sign-in reaches placeholder home
- README documents Auth UI; notes Aspire/API later; AppHost unchanged
- No nested `.git` under the Auth app

## Follow-ups (out of this step)

1. Aspire host for `iM.SSO.Auth`
2. Wire OAuth / end-user login to iM.SSO.Api
3. Consent and client redirect handling
4. Visual alignment with department branding (optional)

## Testing

- Manual: install, start, mock sign-in → home
- No automated FE tests required in this scaffold step
