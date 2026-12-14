# Operator Identity (FE core auth) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement `/api/auth/*` with **tokens-only** responses; profile via `GET auth/me`.

**Architecture:** Operators on `User : EntityBase`; `PasswordHasher`; JWT + rotating refresh (`sid`); role→permissions code map (Admin → `['*']`). No embedded `user` on sign-in/refresh.

**Tech Stack:** .NET 10, EF Core/Npgsql, JwtBearer, Identity.Core PasswordHasher, xUnit + WebApplicationFactory

**Spec:** `docs/superpowers/specs/2026-12-14-operator-identity-design.md`  
**FE note:** AuthService today expects `user` on token responses — FE adapt later; backend ships `TokenResponse` + `me`.

## Global Constraints

- `TokenResponse { accessToken, refreshToken, expiresIn }` only — **no `user` / no AuthResponse**
- `GET auth/me` → `{ id, email, name, permissions }`
- Login by **email**; routes under `/api/auth/*`
- Access TTL 3600s; refresh 7 days; refresh **single-use**
- Seed `admin@example.com` / `moderator@example.com`, password `Qwerty123$`
- No AspNet Identity EF tables; trim Identity.EntityFrameworkCore
- Commit only if user asks; `graphify update .` after code changes

## Review Focus

- Inactive user → sign-in 401 — Task 4
- Refresh reuse after rotation → 401 — Task 4
- Sign-out → subsequent refresh 401 — Task 4
- Token JSON must not include `user` — Task 4
- `me.permissions` is `['*']` for Admin — Task 4

## File structure

| Path | Role |
|------|------|
| `User.cs` + config | `Role`; Email required/unique |
| `Permissions.cs` / `SystemRoles.cs` | Map Admin→`*`; Moderator list |
| `JwtOptions`, `OperatorTokenService` | Issue/rotate/revoke by `sid` |
| `OperatorDbInitializer` | Migrate + seed |
| `Features/Auth/*` | Endpoint group + DTOs |
| `Program.cs` | JWT, policies, initializer |
| `OperatorsAuthTests.cs` (or `AuthEndpointsTests.cs`) | WAF |

---

### Task 1: Model + permission map + packages

**Files:** `User.cs`, `UserConfiguration.cs`, `Permissions.cs`, `SystemRoles.cs`, `iM.SSO.Api.csproj`, `tests/.../PermissionsTests.cs`

**Interfaces:**
- Produces: `User.Role`; Email required; `Permissions.ByRole[Admin] == ["*"]`; `Permissions.Resolve(role) -> string[]` (expand `*` optional for JWT claim list)

- [ ] **Step 1: Tests** — Admin map is `["*"]`; Moderator is non-empty and does not contain `*` unless intentional.

- [ ] **Step 2: Add `Role`; require Email + unique normalized email index; update `Permissions.ByRole`.**

- [ ] **Step 3: Remove Identity.EntityFrameworkCore; add Identity.Core if needed. `dotnet build`. `graphify update .`**

---

### Task 2: Migration + seed

**Files:** EF migration; `OperatorDbInitializer.cs`; `appsettings*.json`; `Program.cs`

**Interfaces:**
- `OperatorDbInitializer.InitializeAsync` — migrate; if no users, seed admin@example.com (Admin, name "Admin") and moderator@example.com (Moderator)

- [ ] **Step 1: `dotnet ef migrations add ...`**
- [ ] **Step 2: Implement initializer + `IPasswordHasher<User>` registration + call from Program**
- [ ] **Step 3: `dotnet build`**

---

### Task 3: Token service

**Files:** `JwtOptions.cs`; `OperatorTokenService.cs`; extend `OperatorRefreshToken` with `SessionId` if missing

**Interfaces:**

```csharp
Task<TokenPairResult> IssueAsync(User user, Guid? sessionId = null, CancellationToken ct = default);
Task<TokenPairResult?> RotateAsync(string refreshToken, CancellationToken ct = default);
Task<TokenPairResult?> ReissueFromAccessAsync(string accessToken, CancellationToken ct = default);
Task<bool> RevokeSessionAsync(string accessToken, CancellationToken ct = default);
// TokenPairResult: AccessToken, RefreshToken, ExpiresIn (seconds) — no User
```

- [ ] **Step 1: Implement issue/rotate/reissue/revoke with TokenHasher + sid in JWT**
- [ ] **Step 2: `dotnet build`. `graphify update .`**

---

### Task 4: `/api/auth` endpoints + WAF

**Files:** `Features/Auth/AuthEndpointGroup.cs` + DTOs; `Program.cs`; WAF tests; README

**Endpoints:** sign-in, refresh, sign-in-with-token, sign-out, me, forgot-password (200), reset-password stub

- [ ] **Step 1: WAF — TokenResponse has exactly three fields; me has permissions; 401/rotation/sign-out**
- [ ] **Step 2: Implement group; wire JWT + policies**
- [ ] **Step 3: `dotnet test` green; README; `graphify update .`**

---

## Spec coverage

| Spec | Task |
|------|------|
| TokenResponse (no user) + email login | 3–4 |
| GET me + permissions | 4 |
| User.Role + map A / `*` | 1 |
| Seed emails | 2 |
| sid + sign-out + refresh rotate | 3–4 |
| forgot stub | 4 |

## Execution

Prefer **Native** — shared Program/DI and one WAF suite in Task 4.
