# Aspire Admin UI Host Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Start `src/iM.SSO.Web` from Aspire AppHost (dashboard resource `web`) with Fuse mock auth unchanged.

**Architecture:** Add `Aspire.Hosting.JavaScript` and register `AddJavaScriptApp("web", …, runScriptName: "start")` with an HTTP endpoint bound to `PORT`. Make npm `start` PORT-aware with default 4222. No API proxy or auth wiring.

**Tech Stack:** Aspire 17.0.1, `Aspire.Hosting.JavaScript`, Angular `ng serve`, npm

## Global Constraints

- Launch only — mock auth stays (`admin@example.com` / `admin`)
- Do not change Api Identity, operator login, or Angular auth code
- No API URL env injection or Angular proxy
- Align JavaScript hosting package version with existing AppHost packages (**17.0.1**)
- Resource name: `web`; path: `../iM.SSO.Web`; script: `start`

---

### Task 1: Wire AppHost + PORT-aware start + README

**Files:**
- Modify: `src/iM.SSO.AppHost/iM.SSO.AppHost.csproj`
- Modify: `src/iM.SSO.AppHost/AppHost.cs`
- Modify: `src/iM.SSO.Web/package.json`
- Modify: `README.md`

**Interfaces:**
- Consumes: existing AppHost postgres + api registration
- Produces: Aspire resource `web` with external HTTP endpoint; `npm start` uses `$PORT` or 4222

- [ ] **Step 1: Add JavaScript hosting package**

In `iM.SSO.AppHost.csproj`, add:

```xml
<PackageReference Include="Aspire.Hosting.JavaScript" Version="17.0.1" />
```

- [ ] **Step 2: Register the web app in AppHost.cs**

Replace `AppHost.cs` contents with:

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithPgAdmin()
    .AddDatabase("sso-db");

builder.AddDotnetProject("api", "../iM.SSO.Api/iM.SSO.Api.csproj")
    .WithReference(postgres)
    .WaitFor(postgres)
    .WithExternalHttpEndpoints();

builder.AddJavaScriptApp("web", "../iM.SSO.Web", runScriptName: "start")
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints();

builder.Build().Run();
```

- [ ] **Step 3: Make npm start PORT-aware**

In `src/iM.SSO.Web/package.json`, set:

```json
"start": "ng serve --port ${PORT:-4222}"
```

- [ ] **Step 4: Build AppHost**

Run:

```bash
dotnet build src/iM.SSO.AppHost -v q
```

Expected: build succeeds (0 errors).

- [ ] **Step 5: Update README**

In **Run (Aspire)** “This starts:” list, add:

- **web** — Fuse admin UI (`src/iM.SSO.Web`)

In **Admin UI (Fuse)**, change the Aspire line from “Not hosted by Aspire yet” to note it also starts via AppHost; keep standalone `npm start`, URL default 4222, mock credentials, and “not wired to iM.SSO.Api yet”.

- [ ] **Step 6: Smoke (manual)**

Run:

```bash
dotnet run --project src/iM.SSO.AppHost
```

Expected: dashboard shows **web**; open its URL; mock login `admin@example.com` / `admin` reaches admin shell. Stop AppHost when done.

Optional: `cd src/iM.SSO.Web && npm start` still serves on 4222.

- [ ] **Step 7: Commit**

```bash
git add src/iM.SSO.AppHost/iM.SSO.AppHost.csproj src/iM.SSO.AppHost/AppHost.cs src/iM.SSO.Web/package.json README.md
git commit -m "$(cat <<'EOF'
Host Fuse admin UI from Aspire AppHost.

EOF
)"
```

---

## Spec coverage

| Spec item | Task |
|-----------|------|
| Aspire.Hosting.JavaScript 17.0.1 | Task 1 Step 1 |
| AddJavaScriptApp web + PORT + external | Task 1 Step 2 |
| PORT-aware start / default 4222 | Task 1 Step 3 |
| README | Task 1 Step 5 |
| Mock auth unchanged | No auth file edits |
