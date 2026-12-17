# EndUsers Slice Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Convert EndUsers from `EndUsersEndpointGroup` to the Auth folder pattern while keeping `POST /api/end-users/register` at the current 201 / 400 / 409 JSON.

**Architecture:** `EndUsersEndpoints` maps `/api/end-users` and delegates to `RegisterEndpoint`. The endpoint runs `ValidationEndpointFilter<RegisterRequest>`, then `RegisterHandler`. The validator owns payload rules and always fails with `"Invalid registration payload."`. The handler owns uniqueness, hashing, and insert, and returns `RegisterOutcome` instead of `IResult`.

**Tech Stack:** .NET 10, Minimal APIs, EF Core, FluentValidation, xUnit + `AuthWebApplicationFactory`

**Spec:** `docs/superpowers/specs/2026-12-17-endusers-slice-design.md`

## Global Constraints

- Keep route `POST /api/end-users/register`, OpenAPI name `RegisterEndUser`, tag `EndUsers`
- Invalid payload stays `400` `{ "error": "Invalid registration payload." }`
- Duplicate / soft-deleted username stays `409` `{ "error": "Username already exists.", "field": "userName" }`
- Duplicate / soft-deleted email stays `409` `{ "error": "Email already exists.", "field": "email" }`
- Success stays `201` `{ id, userName, email, displayName }` with trimmed stored values and no tokens
- Namespaces are file-scoped and match folders
- Do not convert Admin
- Do not switch errors to ProblemDetails
- Commit only if the user asks
- After code changes, run `graphify update .`
- Before exploring code, run `graphify query` when `graphify-out/graph.json` exists

## File structure

| Path | Role |
|------|------|
| `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpoints.cs` | `IEndpointGroup` mapper |
| `src/iM.SSO.Api/Features/EndUsers/Register/RegisterRequest.cs` | Request DTO |
| `src/iM.SSO.Api/Features/EndUsers/Register/RegisterResponse.cs` | Success DTO |
| `src/iM.SSO.Api/Features/EndUsers/Register/RegisterValidator.cs` | Trim + current payload rules |
| `src/iM.SSO.Api/Features/EndUsers/Register/RegisterHandler.cs` | Uniqueness, hash, insert, `RegisterOutcome` |
| `src/iM.SSO.Api/Features/EndUsers/Register/RegisterEndpoint.cs` | HTTP mapping |
| `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs` | Register `RegisterHandler` |
| `README.md` | EndUsers slice note |
| Delete `EndUsersEndpointGroup.cs`, `EndUserDtos.cs` | Old group |

---

### Task 1: Baseline registration tests

**Files:**
- Test: `tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs`

- [ ] **Step 1: Run the existing contract tests**

Run: `dotnet test iM.SSO.slnx --nologo --filter FullyQualifiedName~EndUserRegistrationTests`

Expected: PASS. These tests already encode the HTTP contract.

- [ ] **Step 2: Run the full suite**

Run: `dotnet test iM.SSO.slnx --nologo`

Expected: PASS

---

### Task 2: Add the Register slice and switch discovery

**Files:**
- Create: `src/iM.SSO.Api/Features/EndUsers/Register/RegisterRequest.cs`
- Create: `src/iM.SSO.Api/Features/EndUsers/Register/RegisterResponse.cs`
- Create: `src/iM.SSO.Api/Features/EndUsers/Register/RegisterValidator.cs`
- Create: `src/iM.SSO.Api/Features/EndUsers/Register/RegisterHandler.cs`
- Create: `src/iM.SSO.Api/Features/EndUsers/Register/RegisterEndpoint.cs`
- Create: `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpoints.cs`
- Modify: `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs`
- Delete: `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpointGroup.cs`
- Delete: `src/iM.SSO.Api/Features/EndUsers/EndUserDtos.cs`
- Test: `tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs`

**Interfaces:**
- Consumes: `AppDbContext`, `IPasswordHasher<EndUser>`, `ValidationEndpointFilter<T>`, `IEndpointGroup`
- Produces: `RegisterRequest`, `RegisterResponse`, `RegisterHandler.HandleAsync` → `RegisterOutcome`

Do not leave `EndUsersEndpointGroup` in the assembly after adding `EndUsersEndpoints`. Discovery instantiates every `IEndpointGroup`, and two mappers would register `/register` twice.

- [ ] **Step 1: Create request and response records**

`src/iM.SSO.Api/Features/EndUsers/Register/RegisterRequest.cs`:

```csharp
namespace iM.SSO.Api.Features.EndUsers.Register;

public sealed record RegisterRequest(
    string? UserName,
    string? Email,
    string? Password,
    string? DisplayName);
```

`src/iM.SSO.Api/Features/EndUsers/Register/RegisterResponse.cs`:

```csharp
namespace iM.SSO.Api.Features.EndUsers.Register;

public sealed record RegisterResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);
```

- [ ] **Step 2: Create the validator with current trim and rules**

`src/iM.SSO.Api/Features/EndUsers/Register/RegisterValidator.cs`:

```csharp
using FluentValidation;

namespace iM.SSO.Api.Features.EndUsers.Register;

public sealed class RegisterValidator : AbstractValidator<RegisterRequest>
{
    private const string InvalidPayload = "Invalid registration payload.";

    public RegisterValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            var userName = request.UserName?.Trim() ?? string.Empty;
            var email = request.Email?.Trim() ?? string.Empty;
            var password = request.Password?.Trim() ?? string.Empty;
            var displayName = request.DisplayName?.Trim() ?? string.Empty;

            if (!IsValid(userName, email, password, displayName))
            {
                context.AddFailure(InvalidPayload);
            }
        });
    }

    private static bool IsValid(string userName, string email, string password, string displayName)
    {
        if (userName.Length is < 3 or > 128)
        {
            return false;
        }

        if (email.Length is < 1 or > 256 || !LooksLikeEmail(email))
        {
            return false;
        }

        if (password.Length is < 8 or > 200)
        {
            return false;
        }

        if (displayName.Length is < 1 or > 256)
        {
            return false;
        }

        return true;
    }

    private static bool LooksLikeEmail(string email)
    {
        if (email.Contains(' '))
        {
            return false;
        }

        var at = email.IndexOf('@');
        return at > 0 && at == email.LastIndexOf('@') && at < email.Length - 1;
    }
}
```

- [ ] **Step 3: Create the handler with current uniqueness and insert logic**

`src/iM.SSO.Api/Features/EndUsers/Register/RegisterHandler.cs` must copy uniqueness, hash, insert, and Postgres unique-violation handling from `EndUsersEndpointGroup`, returning `RegisterOutcome` instead of `IResult`. Trim fields again before store. Check username before email. Keep `IgnoreQueryFilters()`.

```csharp
public enum RegisterConflict
{
    None,
    UserName,
    Email,
}

public sealed record RegisterOutcome(
    RegisterResponse? Created,
    RegisterConflict Conflict);
```

- [ ] **Step 4: Create the endpoint and mapper**

`RegisterEndpoint.Map` keeps current OpenAPI metadata, `AllowAnonymous`, and the validation filter. Map `RegisterOutcome` to 201 / 409.

`EndUsersEndpoints` maps `/api/end-users` with tag `EndUsers` and calls `RegisterEndpoint.Map`.

- [ ] **Step 5: Register the handler and remove the old group**

Add `using iM.SSO.Api.Features.EndUsers.Register;` and `services.AddScoped<RegisterHandler>();` in `AddApiFeatures`.

Delete `EndUsersEndpointGroup.cs` and `EndUserDtos.cs`.

- [ ] **Step 6: Run registration tests**

Run: `dotnet test iM.SSO.slnx --nologo --filter FullyQualifiedName~EndUserRegistrationTests`

Expected: PASS

---

### Task 3: README and full verification

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Update the layout note**

Change:

`Auth uses Endpoint → Handler slices; Admin and EndUsers still use endpoint groups until the next pass.`

to:

`Auth and EndUsers use Endpoint → Handler slices; Admin still uses endpoint groups until the next pass.`

- [ ] **Step 2: Run the full suite**

Run: `dotnet test iM.SSO.slnx --nologo`

Expected: PASS

- [ ] **Step 3: Update graphify**

Run: `graphify update .`
