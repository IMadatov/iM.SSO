# Admin Operators Slice Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Convert Admin operators from `AdminsEndpointGroup` to Auth-style slices under `Features/Admin/Admins/`, split into CRUD/archive, security, and sessions, while keeping `/api/admin/admins*` on the current HTTP and OpenAPI contract.

**Architecture:** Three `IEndpointGroup` mappers live in `Admins/`, `Admins/AdminSecurity/`, and `Admins/AdminSessions/`. Each use case has Endpoint + Handler. Create and SetPassword run `ValidationEndpointFilter`. Update stays 404-first in the handler. Shared operator DTOs keep their current type names. Clients stays on `ClientsEndpointGroup`.

**Tech Stack:** .NET 10, Minimal APIs, EF Core, FluentValidation, xUnit + `AuthWebApplicationFactory`

**Spec:** `docs/superpowers/specs/2026-12-17-admin-admins-slice-design.md`

## Global Constraints

- Keep routes, OpenAPI names, tag `AdminOperators`, policies `CanReadAdmins` / `CanWriteAdmins`
- Keep `400` `{ "error": "Invalid admin payload." }`, `"Email is required."`, `"Invalid name."`, `"Invalid password."`, `"One or more roles were not found."`
- Keep `409` `{ "error": "Email already exists." }`
- Keep bare `404`
- Keep OpenAPI schema names `AdminResponse`, `AdminCreateRequest`, `AdminUpdateRequest`, `SetBlockedRequest`, `SetRolesRequest`, `SetPasswordRequest`, `SessionResponse`, `RevokedCountResponse`, `SuccessResponse`
- Create still returns `200`
- Do not convert Clients
- Do not add a validation filter on Update
- Commit only if the user asks
- After code changes, run `graphify update .`
- Before exploring code, run `graphify query` when `graphify-out/graph.json` exists

## File structure

| Path | Role |
|------|------|
| `src/iM.SSO.Api/Features/Admin/Admins/AdminsEndpoints.cs` | CRUD/archive mapper |
| `src/iM.SSO.Api/Features/Admin/Admins/AdminSecurity/AdminSecurityEndpoints.cs` | Security mapper |
| `src/iM.SSO.Api/Features/Admin/Admins/AdminSessions/AdminSessionsEndpoints.cs` | Sessions mapper |
| `src/iM.SSO.Api/Features/Admin/Admins/*.cs` | Shared operator DTOs, mappings, create validator |
| `src/iM.SSO.Api/Features/Admin/Admins/{UseCase}/*` | CRUD Endpoint + Handler |
| `src/iM.SSO.Api/Features/Admin/Admins/AdminSecurity/**` | Security DTOs, validator, slices |
| `src/iM.SSO.Api/Features/Admin/Admins/AdminSessions/**` | Session DTOs and slices |
| `src/iM.SSO.Api/Features/Admin/AdminDtos.cs` | Keep `RoleSummary` and Client DTOs |
| `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs` | Register 15 handlers |
| `tests/iM.SSO.Api.Tests/AdminsEndpointsTests.cs` | CRUD contract tests |
| `tests/iM.SSO.Api.Tests/AdminSecurityEndpointsTests.cs` | Security contract tests |
| `tests/iM.SSO.Api.Tests/AdminSessionsEndpointsTests.cs` | Sessions contract tests |
| `README.md` | Admins slice note |
| Delete `AdminsEndpointGroup.cs` | Old group |

---

### Task 1: Add Admins contract tests and baseline

**Files:**
- Create: `tests/iM.SSO.Api.Tests/AdminsEndpointsTests.cs`
- Create: `tests/iM.SSO.Api.Tests/AdminSecurityEndpointsTests.cs`
- Create: `tests/iM.SSO.Api.Tests/AdminSessionsEndpointsTests.cs`

- [ ] **Step 1: Write the three test classes against current endpoints**

Use the same auth helper as `RolesEndpointsTests`: sign in as `admin@example.com` / `Qwerty123$`.

`AdminsEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Api.Features.Auth;

namespace iM.SSO.Api.Tests;

public sealed class AdminsEndpointsTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public AdminsEndpointsTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Admins_create_list_and_contract_errors_work_for_admin()
    {
        var client = await CreateAuthedClientAsync();
        var email = $"ops-{Guid.NewGuid():N}@example.com";

        var create = await client.PostAsJsonAsync("/api/admin/admins", new
        {
            email,
            name = "Ops User",
            password = "Qwerty123$",
            roleIds = Array.Empty<string>(),
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var id = createdDoc.RootElement.GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));

        var list = await client.GetAsync("/api/admin/admins");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);

        var bad = await client.PostAsJsonAsync("/api/admin/admins", new
        {
            email = "  ",
            name = "Ops User",
            password = "short",
            roleIds = Array.Empty<string>(),
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using var badDoc = await JsonDocument.ParseAsync(await bad.Content.ReadAsStreamAsync());
        Assert.Equal("Invalid admin payload.", badDoc.RootElement.GetProperty("error").GetString());

        var duplicate = await client.PostAsJsonAsync("/api/admin/admins", new
        {
            email,
            name = "Ops User",
            password = "Qwerty123$",
            roleIds = Array.Empty<string>(),
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var duplicateDoc = await JsonDocument.ParseAsync(await duplicate.Content.ReadAsStreamAsync());
        Assert.Equal("Email already exists.", duplicateDoc.RootElement.GetProperty("error").GetString());

        var missing = await client.GetAsync($"/api/admin/admins/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private async Task<HttpClient> CreateAuthedClientAsync()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        var tokens = await login.Content.ReadFromJsonAsync<TokenResponse>(_json);
        Assert.NotNull(tokens);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }
}
```

`AdminSecurityEndpointsTests.cs` creates an operator, then asserts:

```csharp
var password = await client.PutAsJsonAsync($"/api/admin/admins/{id}/password", new { password = "short" });
Assert.Equal(HttpStatusCode.BadRequest, password.StatusCode);
using var passwordDoc = await JsonDocument.ParseAsync(await password.Content.ReadAsStreamAsync());
Assert.Equal("Invalid password.", passwordDoc.RootElement.GetProperty("error").GetString());

var roles = await client.PutAsJsonAsync($"/api/admin/admins/{id}/role", new { roleIds = new[] { Guid.NewGuid().ToString() } });
Assert.Equal(HttpStatusCode.BadRequest, roles.StatusCode);
using var rolesDoc = await JsonDocument.ParseAsync(await roles.Content.ReadAsStreamAsync());
Assert.Equal("One or more roles were not found.", rolesDoc.RootElement.GetProperty("error").GetString());

var block = await client.PutAsJsonAsync($"/api/admin/admins/{id}/block", new { isBlocked = true });
Assert.Equal(HttpStatusCode.OK, block.StatusCode);

var get = await client.GetAsync($"/api/admin/admins/{id}");
Assert.Equal(HttpStatusCode.OK, get.StatusCode);
using var getDoc = await JsonDocument.ParseAsync(await get.Content.ReadAsStreamAsync());
Assert.True(getDoc.RootElement.GetProperty("isBlocked").GetBoolean());
```

Create that operator with a unique email, name `Sec User`, password `Qwerty123$`, empty `roleIds`. Reuse the same authed-client helper.

`AdminSessionsEndpointsTests.cs`:

```csharp
var me = await client.GetAsync("/api/auth/me");
Assert.Equal(HttpStatusCode.OK, me.StatusCode);
using var meDoc = await JsonDocument.ParseAsync(await me.Content.ReadAsStreamAsync());
var id = meDoc.RootElement.GetProperty("id").GetString();

var sessions = await client.GetAsync($"/api/admin/admins/{id}/sessions");
Assert.Equal(HttpStatusCode.OK, sessions.StatusCode);

var missing = await client.DeleteAsync($"/api/admin/admins/{id}/sessions/{Guid.NewGuid()}");
Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
```

- [ ] **Step 2: Run the new tests against current code**

Run: `dotnet test iM.SSO.slnx --nologo --filter "FullyQualifiedName~AdminsEndpointsTests|FullyQualifiedName~AdminSecurityEndpointsTests|FullyQualifiedName~AdminSessionsEndpointsTests"`

Expected: PASS. These assertions describe current behavior.

---

### Task 2: Move shared operator types and add mappings/validators

**Files:**
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminResponse.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/SuccessResponse.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminCreateRequest.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminUpdateRequest.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminCreateValidator.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminMappings.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminSecurity/SetBlockedRequest.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminSecurity/SetRolesRequest.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminSecurity/SetPasswordRequest.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminSecurity/SetPasswordValidator.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminSessions/SessionResponse.cs`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminSessions/RevokedCountResponse.cs`
- Modify: `src/iM.SSO.Api/Features/Admin/AdminDtos.cs`

Do not delete `AdminsEndpointGroup.cs` in this task. After moving DTOs, `AdminsEndpointGroup` still compiles only if it can see the moved types. Prefer finishing Task 3–5 in the same implementation pass before deleting the old group. If the old group and new DTOs cannot coexist because of duplicate type names, keep the old DTOs until the slices compile, then delete the old group in Task 5.

Safer order for this conversion: add slices first while `AdminDtos.cs` still owns the types, then move types, then delete the old group. If that is easier, do Task 2 after Task 3–4 files exist but before deleting `AdminsEndpointGroup`. The required end state is the spec layout.

- [ ] **Step 1: Move DTO records without renaming them**

`AdminResponse`, `AdminCreateRequest`, `AdminUpdateRequest`, and `SuccessResponse` move to `Features/Admin/Admins/` with namespace `iM.SSO.Api.Features.Admin.Admins`.

`SetBlockedRequest`, `SetRolesRequest`, and `SetPasswordRequest` move to `Features/Admin/Admins/AdminSecurity/` with namespace `iM.SSO.Api.Features.Admin.Admins.AdminSecurity`.

`SessionResponse` and `RevokedCountResponse` move to `Features/Admin/Admins/AdminSessions/` with namespace `iM.SSO.Api.Features.Admin.Admins.AdminSessions`.

`AdminDtos.cs` keeps `RoleSummary` and the Client DTOs.

- [ ] **Step 2: Add validators**

`AdminCreateValidator.cs`:

```csharp
using FluentValidation;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class AdminCreateValidator : AbstractValidator<AdminCreateRequest>
{
    public AdminCreateValidator()
    {
        RuleFor(x => x)
            .Must(x =>
                !string.IsNullOrWhiteSpace(x.Email)
                && !string.IsNullOrWhiteSpace(x.Name)
                && !string.IsNullOrWhiteSpace(x.Password)
                && x.Password.Length is >= 8 and <= 200
                && x.Name.Trim().Length <= 120)
            .WithMessage("Invalid admin payload.");
    }
}
```

`SetPasswordValidator.cs`:

```csharp
using FluentValidation;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity;

public sealed class SetPasswordValidator : AbstractValidator<SetPasswordRequest>
{
    public SetPasswordValidator()
    {
        RuleFor(x => x.Password)
            .Must(password => !string.IsNullOrWhiteSpace(password) && password.Length is >= 8 and <= 200)
            .WithMessage("Invalid password.");
    }
}
```

- [ ] **Step 3: Add `AdminMappings` by copying the current helpers**

Namespace `iM.SSO.Api.Features.Admin.Admins`. Copy `ToResponse`, `LoadUsersQuery`, `ParseRoleIds`, `RolesExistAsync`, `MapSortField`, and pagination from `AdminsEndpointGroup`. Make them `public static`. Pagination signature:

```csharp
public static async Task<TableQueryResponse<AdminResponse>> PaginateAsync(
    TableQueryRequest body,
    AppDbContext db,
    bool archive,
    CancellationToken cancellationToken)
```

Keep search, `isBlocked` → `IsActive`, sort mapping, default `OrderBy(Email)`, and `ToResponse` role filtering.

---

### Task 3: Add Admins CRUD slices

**Files:**
- Create the nine CRUD folders listed in the spec under `Features/Admin/Admins/`
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminsEndpoints.cs`

- [ ] **Step 1: Add one Endpoint + Handler per CRUD operation**

Copy `WithName`, summary, description, policy, and `Produces` verbatim from `AdminsEndpointGroup.Map`. Handlers never return `IResult`.

Create outcome:

```csharp
public enum CreateAdminStatus { Created, DuplicateEmail, MissingRoles }

public sealed record CreateAdminOutcome(AdminResponse? Admin, CreateAdminStatus Status);
```

Update outcome:

```csharp
public enum UpdateAdminStatus { Ok, NotFound, EmailRequired, InvalidName, MissingRoles, DuplicateEmail }

public sealed record UpdateAdminOutcome(AdminResponse? Admin, UpdateAdminStatus Status, string? Error);
```

Get / GetArchive / Delete / Repair handlers return `AdminResponse?`.

Create handler keeps duplicate-email before missing-roles, hashes the password, assigns parsed role ids, then reloads with `AdminMappings.LoadUsersQuery`.

Update handler loads the user first; missing returns `NotFound`. Then apply the current email/name/role checks and error strings.

Delete still soft-deletes, sets `IsActive = false`, revokes sessions through `IOperatorTokenService`, then reloads from the archive query.

Repair still clears `IsDeleted` / `DeletedAt` and does not change `IsActive`.

Create endpoint maps handler outcomes to `200`, `409` `{ "error": "Email already exists." }`, or `400` `{ "error": "One or more roles were not found." }`. Attach `ValidationEndpointFilter<AdminCreateRequest>`.

Update endpoint maps outcomes to `404`, `400` with the handler error string, `409` `{ "error": "Email already exists." }`, or `200`.

- [ ] **Step 2: Add `AdminsEndpoints`**

```csharp
using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Features.Admin.Admins.CreateAdmin;
using iM.SSO.Api.Features.Admin.Admins.DeleteAdmin;
using iM.SSO.Api.Features.Admin.Admins.GetAdmin;
using iM.SSO.Api.Features.Admin.Admins.GetArchivedAdmin;
using iM.SSO.Api.Features.Admin.Admins.ListAdmins;
using iM.SSO.Api.Features.Admin.Admins.PaginateAdmins;
using iM.SSO.Api.Features.Admin.Admins.PaginateArchivedAdmins;
using iM.SSO.Api.Features.Admin.Admins.RepairAdmin;
using iM.SSO.Api.Features.Admin.Admins.UpdateAdmin;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class AdminsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/admins").WithTags("AdminOperators");
        ListAdminsEndpoint.Map(group);
        PaginateAdminsEndpoint.Map(group);
        PaginateArchivedAdminsEndpoint.Map(group);
        GetAdminEndpoint.Map(group);
        GetArchivedAdminEndpoint.Map(group);
        CreateAdminEndpoint.Map(group);
        UpdateAdminEndpoint.Map(group);
        DeleteAdminEndpoint.Map(group);
        RepairAdminEndpoint.Map(group);
    }
}
```

---

### Task 4: Add AdminSecurity slices

**Files:**
- Create: `SetAdminBlocked`, `SetAdminRoles`, `SetAdminPassword` Endpoint + Handler folders
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminSecurity/AdminSecurityEndpoints.cs`

- [ ] **Step 1: Add the three security slices**

Copy route metadata from `AdminsEndpointGroup`. `SetAdminPasswordEndpoint` attaches `ValidationEndpointFilter<SetPasswordRequest>`.

`SetAdminRoles` outcome:

```csharp
public enum SetAdminRolesStatus { Ok, NotFound, MissingRoles }

public sealed record SetAdminRolesOutcome(AdminResponse? Admin, SetAdminRolesStatus Status);
```

`SetAdminBlockedHandler` returns `AdminResponse?`, sets `IsActive = !IsBlocked`, and revokes sessions when blocking.

`SetAdminPasswordHandler` returns `SuccessResponse?` (`null` means missing). It hashes the password and revokes all sessions. It does not re-check password length.

- [ ] **Step 2: Add `AdminSecurityEndpoints`**

```csharp
using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminBlocked;
using iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminPassword;
using iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminRoles;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity;

public sealed class AdminSecurityEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/admins").WithTags("AdminOperators");
        SetAdminBlockedEndpoint.Map(group);
        SetAdminRolesEndpoint.Map(group);
        SetAdminPasswordEndpoint.Map(group);
    }
}
```

---

### Task 5: Add AdminSessions slices, register DI, remove the old group

**Files:**
- Create: `ListAdminSessions`, `RevokeAdminSessions`, `RevokeAdminSession` Endpoint + Handler folders
- Create: `src/iM.SSO.Api/Features/Admin/Admins/AdminSessions/AdminSessionsEndpoints.cs`
- Modify: `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs`
- Delete: `src/iM.SSO.Api/Features/Admin/AdminsEndpointGroup.cs`

Do not leave `AdminsEndpointGroup` in the assembly after adding the three mappers. Duplicate `IEndpointGroup` routes would double-map `/api/admin/admins`.

- [ ] **Step 1: Add the three session slices**

Copy current list/revoke behavior, including grouped `SessionResponse` placeholders and `IsCurrent: false`. `ListAdminSessionsHandler` returns `SessionResponse[]?` where `null` means missing operator. `RevokeAdminSessionsHandler` returns `RevokedCountResponse?`. `RevokeAdminSessionHandler` returns `SuccessResponse?`.

- [ ] **Step 2: Add `AdminSessionsEndpoints`**

```csharp
using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Features.Admin.Admins.AdminSessions.ListAdminSessions;
using iM.SSO.Api.Features.Admin.Admins.AdminSessions.RevokeAdminSession;
using iM.SSO.Api.Features.Admin.Admins.AdminSessions.RevokeAdminSessions;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSessions;

public sealed class AdminSessionsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/admins").WithTags("AdminOperators");
        ListAdminSessionsEndpoint.Map(group);
        RevokeAdminSessionsEndpoint.Map(group);
        RevokeAdminSessionEndpoint.Map(group);
    }
}
```

- [ ] **Step 3: Register all 15 handlers in `AddApiFeatures`**

```csharp
services.AddScoped<ListAdminsHandler>();
services.AddScoped<PaginateAdminsHandler>();
services.AddScoped<PaginateArchivedAdminsHandler>();
services.AddScoped<GetAdminHandler>();
services.AddScoped<GetArchivedAdminHandler>();
services.AddScoped<CreateAdminHandler>();
services.AddScoped<UpdateAdminHandler>();
services.AddScoped<DeleteAdminHandler>();
services.AddScoped<RepairAdminHandler>();
services.AddScoped<SetAdminBlockedHandler>();
services.AddScoped<SetAdminRolesHandler>();
services.AddScoped<SetAdminPasswordHandler>();
services.AddScoped<ListAdminSessionsHandler>();
services.AddScoped<RevokeAdminSessionsHandler>();
services.AddScoped<RevokeAdminSessionHandler>();
```

Add the matching `using` directives for each handler namespace.

- [ ] **Step 4: Delete `AdminsEndpointGroup.cs` and run the new tests**

Run: `dotnet test iM.SSO.slnx --nologo --filter "FullyQualifiedName~AdminsEndpointsTests|FullyQualifiedName~AdminSecurityEndpointsTests|FullyQualifiedName~AdminSessionsEndpointsTests"`

Expected: PASS

---

### Task 6: README and full verification

- [ ] **Step 1: Update README**

`Auth, EndUsers, Roles, and Admins use Endpoint → Handler slices; Clients still uses an endpoint group until the next pass.`

- [ ] **Step 2: Run the full suite**

Run: `dotnet test iM.SSO.slnx --nologo`

Expected: PASS

- [ ] **Step 3: Update graphify**

Run: `graphify update .`
