# Admin Application Clients Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Backend admin CRUD for OAuth application clients (`/api/admin/clients`) with hashed secrets shown once, soft-delete/archive/repair, and `clients.read` / `clients.manage` auth.

**Architecture:** Mirror Admins/Roles VSA — `ApplicationClient : EntityBase`, EF config + migration, `ClientsEndpointGroup` under `/api/admin/clients`, `IPasswordHasher<ApplicationClient>` for secrets, JSON `redirectUris`, store RPS only (no runtime throttle).

**Tech Stack:** .NET 10, EF Core / Npgsql, Identity.Core `PasswordHasher`, Minimal APIs, xUnit + `AuthWebApplicationFactory`

**Spec:** `docs/superpowers/specs/2026-12-15-admin-clients-design.md`

## Global Constraints

- Backend only — no FE / Orval / OAuth authorize-token
- Secret plaintext only on create + rotate; never on get/list/update
- `ClientId` stored normalized (trim + lower invariant); **unique index including soft-deleted**
- Repair path matches Admins/Roles: `GET /api/admin/clients/repair/{id}`
- Commit only if user asks; run `graphify update .` after code changes

## Review Focus

- Create/rotate return `clientSecret`; get/list omit it — Task 4–5
- Duplicate `clientId` → 409 even if other row archived — Task 4–5
- Invalid redirect (relative / fragment / empty) → 400 — Task 4–5
- Moderator without `clients.manage` cannot mutate — Task 5
- Soft-delete → archive pagination; repair restores — Task 5

## File structure

| Path | Role |
|------|------|
| `Entities/ApplicationClient.cs` | Client entity |
| `Configurations/ApplicationClientConfiguration.cs` | Table, unique `ClientId`, jsonb redirects |
| `AppDbContext.cs` | `DbSet<ApplicationClient>` |
| EF migration | `ApplicationClients` table |
| `Permissions.cs` / `AuthorizationPolicies.cs` | `clients.read` + `CanReadClients` |
| `ClientSecretGenerator.cs` | Random URL-safe secret |
| `AdminDtos.cs` | Client DTOs |
| `ClientsEndpointGroup.cs` | Admin APIs |
| `Program.cs` | `IPasswordHasher<ApplicationClient>` |
| `ClientsEndpointsTests.cs` | WAF integration tests |

---

### Task 1: Entity, config, permissions, secret helper

**Files:**
- Create: `src/iM.SSO.Api/Common/Persistence/Entities/ApplicationClient.cs`
- Create: `src/iM.SSO.Api/Common/Persistence/Configurations/ApplicationClientConfiguration.cs`
- Create: `src/iM.SSO.Api/Common/Security/ClientSecretGenerator.cs`
- Create: `tests/iM.SSO.Api.Tests/ClientSecretGeneratorTests.cs`
- Modify: `src/iM.SSO.Api/Common/Persistence/AppDbContext.cs`
- Modify: `src/iM.SSO.Api/Common/Identity/Permissions.cs`
- Modify: `src/iM.SSO.Api/Common/Identity/AuthorizationPolicies.cs`
- Modify: `src/iM.SSO.Api/Program.cs`

**Interfaces:**
- Produces: `ApplicationClient` with `ClientId`, `Name`, `ClientSecretHash`, `RedirectUris` (`List<string>`), `RequestsPerSecond`, `IsEnabled`
- Produces: `Permissions.ClientsRead = "clients.read"`; Catalog + Moderator seed include it; `CanReadClients` policy
- Produces: `ClientSecretGenerator.Create()` → non-empty URL-safe string (~32 bytes entropy)

- [ ] **Step 1: Failing test for secret generator**

```csharp
public sealed class ClientSecretGeneratorTests
{
    [Fact]
    public void Create_returns_url_safe_secret_with_high_entropy()
    {
        var a = ClientSecretGenerator.Create();
        var b = ClientSecretGenerator.Create();
        Assert.False(string.IsNullOrWhiteSpace(a));
        Assert.NotEqual(a, b);
        Assert.True(a.Length >= 32);
        Assert.Matches("^[A-Za-z0-9_-]+$", a);
    }
}
```

- [ ] **Step 2: Run test — expect fail (type missing)**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter ClientSecretGeneratorTests`

- [ ] **Step 3: Implement entity + config + generator + permissions + policy + hasher DI**

`ApplicationClient.cs`:

```csharp
namespace iM.SSO.Api.Common.Persistence.Entities;

public class ApplicationClient : EntityBase
{
    public string ClientId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ClientSecretHash { get; set; } = string.Empty;
    public List<string> RedirectUris { get; set; } = [];
    public int RequestsPerSecond { get; set; } = 10;
    public bool IsEnabled { get; set; } = true;
}
```

`ApplicationClientConfiguration.cs`:

```csharp
builder.ToTable("application_clients");
builder.Property(x => x.ClientId).HasMaxLength(128).IsRequired();
builder.HasIndex(x => x.ClientId).IsUnique();
builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
builder.Property(x => x.ClientSecretHash).HasMaxLength(512).IsRequired();
builder.Property(x => x.RedirectUris).HasColumnType("jsonb").IsRequired();
builder.Property(x => x.RequestsPerSecond).IsRequired();
builder.Property(x => x.IsEnabled).IsRequired();
```

(Use Npgsql jsonb mapping for `List<string>` — if the provider needs an explicit conversion, add `HasConversion` with `JsonSerializer` serialize/deserialize to `string[]`/`List<string>`.)

`ClientSecretGenerator.cs`:

```csharp
public static class ClientSecretGenerator
{
    public static string Create()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
```

Permissions: add `ClientsRead = "clients.read"` to const + `Catalog`; Moderator seed → `[AdminRead, ClientsRead, ClientsManage, EventsRead, RoleRead]`.

Policies: `CanReadClients = "CanReadClients"`; `AddPolicy(CanReadClients, … Has(Permissions.ClientsRead))`.

`AppDbContext`: `public DbSet<ApplicationClient> ApplicationClients => Set<ApplicationClient>();`

`Program.cs`: `builder.Services.AddSingleton<IPasswordHasher<ApplicationClient>, PasswordHasher<ApplicationClient>>();`

- [ ] **Step 4: Run generator test — expect pass; `dotnet build`**

- [ ] **Step 5: `graphify update .`**

---

### Task 2: EF migration

**Files:**
- Create: `src/iM.SSO.Api/Common/Persistence/Migrations/<timestamp>_AddApplicationClients.cs` (+ Designer/Snapshot updates)

**Interfaces:**
- Produces: `application_clients` table with unique `ClientId`, jsonb `RedirectUris`

- [ ] **Step 1: Add migration**

Run from repo (adjust startup project if needed):

```bash
dotnet ef migrations add AddApplicationClients \
  --project src/iM.SSO.Api/iM.SSO.Api.csproj \
  --output-dir Common/Persistence/Migrations
```

- [ ] **Step 2: Verify migration creates `application_clients` with unique index on `ClientId`; `dotnet build`**

- [ ] **Step 3: `graphify update .`**

---

### Task 3: DTOs + `ClientsEndpointGroup`

**Files:**
- Modify: `src/iM.SSO.Api/Features/Admin/AdminDtos.cs`
- Create: `src/iM.SSO.Api/Features/Admin/ClientsEndpointGroup.cs`

**Interfaces:**
- Consumes: `ApplicationClient`, `ClientSecretGenerator`, `IPasswordHasher<ApplicationClient>`, `TableQueryRequest` / queryable helpers, `AuthorizationPolicies.CanReadClients` / `CanManageClients`
- Produces: routes under `/api/admin/clients` per spec (list, pagination, pagination/archive, get, archive get, create, update, delete, repair, rotate-secret)

**DTO records** (append to `AdminDtos.cs`):

```csharp
public sealed record ClientResponse(
    string Id,
    string ClientId,
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt);

public sealed record ClientCreateRequest(
    string ClientId,
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool? IsEnabled);

public sealed record ClientUpdateRequest(
    string? ClientId,
    string? Name,
    IReadOnlyList<string>? RedirectUris,
    int? RequestsPerSecond,
    bool? IsEnabled);

public sealed record ClientSecretResponse(
    string Id,
    string ClientId,
    string ClientSecret);
```

**Endpoint group sketch** (mirror `RolesEndpointGroup` / `AdminsEndpointGroup`):

- Tag: `AdminClients`
- Map group `/api/admin/clients`
- Create: validate → normalize `clientId` with `Trim().ToLowerInvariant()` → uniqueness via `IgnoreQueryFilters()` → generate secret → `hasher.HashPassword(entity, secret)` → save → return `ClientSecretResponse`
- Update: no secret; same validation for fields present
- Delete: `SoftDelete`
- Repair: `GET /repair/{id}` + `IgnoreQueryFilters` + clear delete flags
- Rotate: new secret, replace hash, return `ClientSecretResponse`
- List/get/archive: project to `ClientResponse` only (never hash/secret)
- Pagination: `ApplyFilters` / `ApplySort` / `ToPagedResultAsync` like Admins; archive uses `IgnoreQueryFilters().Where(c => c.IsDeleted)`

**Validation helpers** (private static on the endpoint group):

```csharp
static bool TryNormalizeClientId(string? raw, out string clientId, out string? error);
static bool TryNormalizeRedirectUris(IReadOnlyList<string>? raw, out List<string> uris, out string? error);
// Absolute URI, no fragment; distinct (Ordinal); non-empty list required on create
static bool TryValidateRps(int rps, out string? error); // >= 1
```

Uniqueness check **must** use `db.ApplicationClients.IgnoreQueryFilters()` so archived ids still conflict.

- [ ] **Step 1: Implement DTOs + full endpoint group**

- [ ] **Step 2: `dotnet build` — expect success; OpenAPI discovers `AdminClients`**

- [ ] **Step 3: `graphify update .`**

---

### Task 4: Integration tests

**Files:**
- Create: `tests/iM.SSO.Api.Tests/ClientsEndpointsTests.cs`

**Interfaces:**
- Consumes: `AuthWebApplicationFactory`, seed `admin@example.com` / `moderator@example.com`, password `Qwerty123$`

- [ ] **Step 1: Write tests** (single class, multiple facts OK)

Cover at least:

1. **Admin happy path** — create → response has `clientSecret` → GET by id has no `clientSecret` → list omits secret → update redirects/RPS/`isEnabled` → rotate returns new secret ≠ old → delete → archive pagination contains id → repair → active again  
2. **Validation** — empty redirects / bad URI with `#` / RPS `0` → 400; duplicate `clientId` → 409  
3. **Auth** — sign in as moderator (has read+manage after seed) can create; optional: create a user/role with only `clients.read` via admin APIs (or temporarily assert catalog contains `clients.read`) and ensure mutate requires manage — simplest path: call create **without** token → 401; with admin OK  
4. **Permissions catalog** — `GET /api/admin/permissions` includes resource `clients` with actions `read` and `manage`

Use `JsonDocument` / `ReadFromJsonAsync` like `RolesEndpointsTests`. For moderator seed: after Task 1, fresh DB seed includes `clients.read`; existing DBs from older seeds may lack it — tests use EnsureCreated/Migrate on empty WAF DB so seed runs.

Example create body:

```csharp
new {
  clientId = "hr-portal",
  name = "HR Portal",
  redirectUris = new[] { "https://hr.example.gov/callback" },
  requestsPerSecond = 20,
  isEnabled = true
}
```

- [ ] **Step 2: Run tests — expect fail until Task 3 complete; after Task 3 expect pass**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter ClientsEndpointsTests`

- [ ] **Step 3: Fix any gaps; re-run until green**

- [ ] **Step 4: `graphify update .`**

---

### Task 5: README status blurb (optional polish)

**Files:**
- Modify: `README.md` Status section — one short bullet that admin clients APIs exist (`/api/admin/clients`), secret once, no OAuth protocol yet

- [ ] **Step 1: Add Status note under operator auth / queryable sections**
- [ ] **Step 2: Done**

---

## Spec coverage checklist

| Spec item | Task |
|-----------|------|
| `ApplicationClient` + migration | 1–2 |
| `/api/admin/clients` CRUD + archive + repair + rotate | 3 |
| Hash secret; plaintext create/rotate only | 3–4 |
| `clients.read` + `clients.manage` + Moderator seed | 1 |
| Redirect / RPS / unique clientId validation | 3–4 |
| Integration tests | 4 |
| No FE / OAuth protocol | (out of scope) |
| RPS stored not enforced | 3 (field only) |
