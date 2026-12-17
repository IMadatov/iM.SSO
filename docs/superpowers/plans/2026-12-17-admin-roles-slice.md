# Admin Roles Slice Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Convert Admin Roles from `RolesEndpointGroup` to Auth-style slices while keeping `/api/admin/roles*` and `/api/admin/permissions` on the current HTTP and OpenAPI contract.

**Architecture:** `RolesEndpoints` maps the Roles group and permission catalog. Each use case has Endpoint + Handler. Create/Update run `ValidationEndpointFilter<RoleWriteRequest>` with `RoleWriteValidator`. Handlers keep uniqueness, 404, archive, and persistence. Shared `RoleResponse` / `RoleWriteRequest` keep their current type names.

**Tech Stack:** .NET 10, Minimal APIs, EF Core, FluentValidation, xUnit + `AuthWebApplicationFactory`

**Spec:** `docs/superpowers/specs/2026-12-17-admin-roles-slice-design.md`

## Global Constraints

- Keep routes, OpenAPI names, tag `AdminRoles`, policies `CanReadRoles` / `CanWriteRoles`
- Keep `400` `{ "error": "Name is required." }` and `{ "error": "Unknown permission: {permission}" }`
- Keep `409` `{ "error": "Role name already exists." }`
- Keep bare `404`
- Keep OpenAPI schema names `RoleResponse` and `RoleWriteRequest`
- Create still returns `200`
- Do not convert Clients or Admins
- Commit only if the user asks
- After code changes, run `graphify update .`
- Before exploring code, run `graphify query` when `graphify-out/graph.json` exists

## File structure

| Path | Role |
|------|------|
| `src/iM.SSO.Api/Features/Admin/RolesEndpoints.cs` | `IEndpointGroup` mapper |
| `src/iM.SSO.Api/Features/Admin/Roles/RoleResponse.cs` | Response DTO, OpenAPI name unchanged |
| `src/iM.SSO.Api/Features/Admin/Roles/RoleWriteRequest.cs` | Write DTO, OpenAPI name unchanged |
| `src/iM.SSO.Api/Features/Admin/Roles/RoleWriteValidator.cs` | Create/Update payload rules |
| `src/iM.SSO.Api/Features/Admin/Roles/RoleMappings.cs` | `ToResponse` + shared pagination |
| `src/iM.SSO.Api/Features/Admin/Roles/{UseCase}/*` | One Endpoint + Handler per operation |
| `src/iM.SSO.Api/Features/Admin/AdminDtos.cs` | Drop RoleResponse/RoleWriteRequest; keep RoleSummary |
| `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs` | Register Roles handlers |
| `tests/iM.SSO.Api.Tests/RolesEndpointsTests.cs` | Extended contract assertions |
| `README.md` | Roles slice note |
| Delete `RolesEndpointGroup.cs` | Old group |

---

### Task 1: Extend Roles contract tests

**Files:**
- Modify: `tests/iM.SSO.Api.Tests/RolesEndpointsTests.cs`

- [ ] **Step 1: Add the missing assertions to the existing test**

Keep the current catalog/create/list flow. After the unknown-permission POST, assert the error body. Then add blank-name, duplicate-name, and missing-id cases in the same test or follow-up facts.

```csharp
Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
using var badDoc = await JsonDocument.ParseAsync(await bad.Content.ReadAsStreamAsync());
Assert.Equal("Unknown permission: not.real", badDoc.RootElement.GetProperty("error").GetString());

var blank = await client.PostAsJsonAsync("/api/admin/roles", new { name = "  ", permissions = Array.Empty<string>() });
Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
using var blankDoc = await JsonDocument.ParseAsync(await blank.Content.ReadAsStreamAsync());
Assert.Equal("Name is required.", blankDoc.RootElement.GetProperty("error").GetString());

var duplicate = await client.PostAsJsonAsync("/api/admin/roles", new
{
    name = "Editors",
    permissions = new[] { Permissions.EventsRead },
});
Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
using var duplicateDoc = await JsonDocument.ParseAsync(await duplicate.Content.ReadAsStreamAsync());
Assert.Equal("Role name already exists.", duplicateDoc.RootElement.GetProperty("error").GetString());

var missing = await client.GetAsync($"/api/admin/roles/{Guid.NewGuid()}");
Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
```

- [ ] **Step 2: Run the Roles tests against current code**

Run: `dotnet test iM.SSO.slnx --nologo --filter FullyQualifiedName~RolesEndpointsTests`

Expected: PASS. These assertions describe current behavior.

---

### Task 2: Add Roles slices and remove the old group

**Files:**
- Create all files in the spec layout
- Modify: `AdminDtos.cs`, `FeatureServiceExtensions.cs`
- Delete: `RolesEndpointGroup.cs`

Do not leave `RolesEndpointGroup` in the assembly after adding `RolesEndpoints`.

- [ ] **Step 1: Move shared DTOs and add mapping/validator**

`RoleResponse` and `RoleWriteRequest` move to `Features/Admin/Roles/` with namespace `iM.SSO.Api.Features.Admin.Roles`. Remove them from `AdminDtos.cs`.

`RoleWriteValidator`:

```csharp
using FluentValidation;
using iM.SSO.Shared.Auth;

namespace iM.SSO.Api.Features.Admin.Roles;

public sealed class RoleWriteValidator : AbstractValidator<RoleWriteRequest>
{
    public RoleWriteValidator()
    {
        RuleFor(x => x.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("Name is required.");

        RuleForEach(x => x.Permissions)
            .Must(permission => !string.IsNullOrWhiteSpace(permission) && Permissions.IsKnown(permission))
            .WithMessage((_, permission) => $"Unknown permission: {permission}")
            .When(x => x.Permissions is not null);
    }
}
```

`RoleMappings.ToResponse` copies the current projection. Add `PaginateAsync(TableQueryRequest body, AppDbContext db, bool archive, CancellationToken)` with the current Roles pagination query.

- [ ] **Step 2: Add one Endpoint + Handler per operation**

Copy route metadata from `RolesEndpointGroup`. Create/Update attach the validation filter. Handlers return DTOs or outcome records, never `IResult`.

Create outcome:

```csharp
public sealed record CreateRoleOutcome(RoleResponse? Created, bool DuplicateName);
```

Update outcome:

```csharp
public enum UpdateRoleStatus { Ok, NotFound, DuplicateName }

public sealed record UpdateRoleOutcome(RoleResponse? Role, UpdateRoleStatus Status);
```

Get/Delete/Repair handlers return `RoleResponse?`.

- [ ] **Step 3: Add `RolesEndpoints` and register handlers**

`RolesEndpoints.Map` creates `/api/admin/roles` with tag `AdminRoles`, calls each slice, and maps `ListPermissionCatalog` for `/api/admin/permissions`.

Register all ten handlers in `AddApiFeatures`.

- [ ] **Step 4: Delete `RolesEndpointGroup.cs` and run Roles tests**

Run: `dotnet test iM.SSO.slnx --nologo --filter FullyQualifiedName~RolesEndpointsTests`

Expected: PASS

---

### Task 3: README and full verification

- [ ] **Step 1: Update README**

`Auth, EndUsers, and Roles use Endpoint → Handler slices; Clients and Admins still use endpoint groups until the next pass.`

- [ ] **Step 2: Run the full suite**

Run: `dotnet test iM.SSO.slnx --nologo`

Expected: PASS

- [ ] **Step 3: Update graphify**

Run: `graphify update .`
