# Admin UI Fuse Scaffold Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Scaffold a runnable Fuse admin SPA at `src/iM.SSO.Web` with demo/mock auth only — no API wiring, no Aspire, no Auth (sign-in) app.

**Architecture:** Generate the official `fuse-schematics` Angular 20 + PrimeNG + Tailwind admin starter into the monorepo under `src/`. Keep starter defaults (including `environment.devMock`). Document run steps in the root README. End-user SSO Auth UI remains a future second app.

**Tech Stack:** Node.js ≥ 20.19, npm ≥ 9, `@angular-devkit/schematics-cli`, `fuse-schematics` (aliases: `new` / `fuse-starter`), Angular 20.3, PrimeNG 20, Tailwind 3, Transloco

## Global Constraints

- UI-only scope — do not change `iM.SSO.Api`, AppHost, or backend Identity
- Path must be exactly `src/iM.SSO.Web` (not a dasherized sibling left behind)
- Pass `--skipGit` — never create a nested `.git` under the web app
- Keep Fuse demo/mock auth (`admin@example.com` / `admin`, port **4222**)
- No Aspire hosting, no CRUD feature generation, no Auth app in this plan
- After any code/docs change that lands files under `src/iM.SSO.Web`, do not run `graphify update` unless those files are modified by hand beyond the schematic output (schematic bulk add is fine; optional `graphify update .` after commit if the repo graph is maintained)

---

## File structure (expected after Task 2)

```
src/iM.SSO.Web/
├── src/
│   ├── @ui/
│   ├── app/
│   │   ├── core/                 # auth, http, dev-mock, navigation, …
│   │   ├── layout/
│   │   ├── modules/
│   │   │   ├── admin/
│   │   │   └── auth/             # Fuse mock sign-in (keep as-is)
│   │   └── shared/
│   ├── assets/
│   ├── environments/
│   └── styles/
├── angular.json
├── package.json
├── tailwind.config.js
├── eslint.config.js
└── THIRD-PARTY-NOTICES.md
```

Root docs:

- Modify: `README.md` — admin UI run section + layout tree + Auth-later note

---

### Task 1: Tooling prerequisites

**Files:**
- Create: none
- Modify: none
- Test: shell version checks

**Interfaces:**
- Consumes: none
- Produces: global CLIs available — `schematics` and `fuse-schematics` package resolvable as collection `fuse-schematics`

- [ ] **Step 1: Check Node and npm**

Run:

```bash
node -v
npm -v
```

Expected: Node `v20.19.0` or higher (CI uses 22); npm `9.0.0` or higher. If Node is too old, stop and install/use a compliant version before continuing.

- [ ] **Step 2: Install schematics CLI and fuse-schematics globally**

Run:

```bash
npm install -g @angular-devkit/schematics-cli
npm install -g fuse-schematics
```

Expected: both install without error.

- [ ] **Step 3: Confirm the `new` schematic is listed**

Run:

```bash
schematics fuse-schematics:new --help
```

Expected: help text mentioning options including `--directory` / `--dir`, `--skipInstall`, `--skipGit`.

- [ ] **Step 4: Commit nothing**

No repo changes yet — skip commit.

---

### Task 2: Generate Fuse starter at `src/iM.SSO.Web`

**Files:**
- Create: `src/iM.SSO.Web/**` (full Fuse starter tree from schematic)
- Modify: none (except rename/`package.json` name if schematic dasherizes the folder)
- Test: filesystem layout checks

**Interfaces:**
- Consumes: `schematics fuse-schematics:new` with `--directory src --skipGit`
- Produces: runnable app root at `src/iM.SSO.Web` with `package.json`, `angular.json`, and `src/app/`

- [ ] **Step 1: Ensure target path is free**

Run from repo root:

```bash
cd /home/user01/Documents/GitHub/iM.SSO
test ! -e src/iM.SSO.Web && test ! -e src/i-m.sso.web && test ! -e src/im-sso-web
ls src
```

Expected: `src/iM.SSO.Web` (and common dasherize variants) do not exist; `ls src` shows existing .NET projects only.

- [ ] **Step 2: Generate the starter (skip nested git)**

Run from repo root:

```bash
cd /home/user01/Documents/GitHub/iM.SSO
schematics fuse-schematics:new iM.SSO.Web --directory src --skipGit
```

Expected: schematic completes; `npm install` runs unless you passed `--skipInstall` (default is install on). A new folder appears under `src/` — name may be dasherized (e.g. `i-m.sso.web` / `im-sso-web`) depending on the schematic’s `dasherize`.

If the command fails because `new` is not found, retry with the documented alias:

```bash
schematics fuse-schematics:fuse-starter iM.SSO.Web --directory src --skipGit
```

- [ ] **Step 3: Normalize folder name to `src/iM.SSO.Web`**

Run:

```bash
cd /home/user01/Documents/GitHub/iM.SSO
ls -d src/*/
```

If the created folder is **not** exactly `src/iM.SSO.Web`, rename it:

```bash
# Example only — use the actual folder name from ls:
mv src/<generated-folder-name> src/iM.SSO.Web
```

Then set the npm package name (keep scoped-safe lowercase):

```bash
# In src/iM.SSO.Web/package.json, set:
#   "name": "im-sso-web"
```

Use a JSON-aware edit (or open the file) so `"name"` is `"im-sso-web"`. Do not change other Fuse defaults.

- [ ] **Step 4: Assert no nested git repo**

Run:

```bash
test ! -d /home/user01/Documents/GitHub/iM.SSO/src/iM.SSO.Web/.git
ls /home/user01/Documents/GitHub/iM.SSO/src/iM.SSO.Web/package.json \
   /home/user01/Documents/GitHub/iM.SSO/src/iM.SSO.Web/angular.json
```

Expected: no `.git` directory under the web app; `package.json` and `angular.json` exist.

- [ ] **Step 5: Confirm core app folders exist**

Run:

```bash
cd /home/user01/Documents/GitHub/iM.SSO/src/iM.SSO.Web
ls src/app/core src/app/modules/auth src/environments
```

Expected: those paths exist (Fuse auth + core + environments).

- [ ] **Step 6: Commit the scaffold**

```bash
cd /home/user01/Documents/GitHub/iM.SSO
git add src/iM.SSO.Web
git status
git commit -m "$(cat <<'EOF'
Add Fuse admin SPA scaffold at src/iM.SSO.Web.

EOF
)"
```

Do **not** stage unrelated dirty backend files. If `src/iM.SSO.Web` includes a huge `node_modules/`, ensure `.gitignore` inside the app ignores it (Fuse starter normally does). Confirm `git status` does not list `node_modules` files before commit.

---

### Task 3: Verify mock login and document in README

**Files:**
- Create: none
- Modify: `README.md`
- Test: `npm start` + browser smoke (manual)

**Interfaces:**
- Consumes: Fuse `environment.devMock` sign-in — `admin@example.com` / `admin` on `http://localhost:4222`
- Produces: README section for Admin UI; documented Auth-UI-later boundary

- [ ] **Step 1: Install deps if `node_modules` missing**

Run:

```bash
cd /home/user01/Documents/GitHub/iM.SSO/src/iM.SSO.Web
test -d node_modules || npm install
```

Expected: `node_modules` present afterward; install exits 0.

- [ ] **Step 2: Start the app**

Run:

```bash
cd /home/user01/Documents/GitHub/iM.SSO/src/iM.SSO.Web
npm start
```

Expected: Angular/Vite-or-dev-server starts and serves **http://localhost:4222** (or the port printed in the terminal — use that URL if different). Leave the process running for Step 3.

- [ ] **Step 3: Smoke-test mock auth**

In a browser:

1. Open `http://localhost:4222` (or the printed URL)
2. Sign in with `admin@example.com` / `admin`
3. Confirm the admin shell/layout loads (navigation visible)

Expected: login succeeds without a live iM.SSO API (devMock).

Stop the dev server after verification (`Ctrl+C`).

- [ ] **Step 4: Update root README**

Modify `/home/user01/Documents/GitHub/iM.SSO/README.md`:

1. In **Solution layout**, add `src/iM.SSO.Web` as the Fuse admin UI (note it is not part of the `.slnx` .NET projects).
2. Add an **Admin UI** section after **Run (Aspire)** (or after API docs) with exactly this content shape:

```markdown
## Admin UI (Fuse)

Operator admin SPA (Angular). End-user SSO sign-in UI is a separate app later.

```bash
cd src/iM.SSO.Web
npm start
```

- URL: http://localhost:4222
- Dev mock login: `admin@example.com` / `admin`
- Not hosted by Aspire yet; not wired to iM.SSO.Api yet
```

3. Keep existing Aspire / API docs sections intact aside from the layout tree update.

- [ ] **Step 5: Commit README**

```bash
cd /home/user01/Documents/GitHub/iM.SSO
git add README.md
git commit -m "$(cat <<'EOF'
Document Fuse admin UI location and local run steps.

EOF
)"
```

---

## Spec coverage (self-review)

| Spec requirement | Task |
|------------------|------|
| Generate at `src/iM.SSO.Web` via fuse-schematics | Task 2 |
| `--skipGit` / no nested git | Task 2 Steps 2–4 |
| Keep demo/mock auth | Task 2 (no auth edits) + Task 3 smoke |
| README run docs + Auth later | Task 3 Step 4 |
| No API / Aspire / Auth app / CRUD | Global Constraints + no tasks for those |

No placeholders left. Package folder rename path is explicit when dasherize differs from `iM.SSO.Web`.
