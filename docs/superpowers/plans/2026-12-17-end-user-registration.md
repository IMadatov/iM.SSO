# End-user Registration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add public `POST /api/end-users/register` so a department end-user can create their own `end_users` row. No Auth UI, sign-in, tokens, or sign-in logs.

**Architecture:** Thin `EndUsersEndpointGroup` discovered by existing `MapEndpointGroups`. Inline validation, uniqueness via `IgnoreQueryFilters`, password hash via already-registered `IPasswordHasher<EndUser>`. Operator `/api/auth/*` stays unchanged.

**Tech Stack:** .NET 10 Minimal APIs, EF Core in-memory tests, `PasswordHasher<EndUser>`, xUnit + `AuthWebApplicationFactory`

**Spec:** `docs/superpowers/specs/2026-12-17-end-user-registration-design.md`

## Global Constraints

- End-users live in `end_users`, never in operator `users`
- Endpoint: `POST /api/end-users/register`. Tag `EndUsers`. Anonymous. No JWT
- Request JSON camelCase: `userName`, `email`, `password`, `displayName`
- Trim all string fields, including password, before validation
- After trim: `userName` length 3–128 (no extra character-set rule); `email` length 1–256, no spaces, exactly one `@`, non-empty local part and domain (dot in domain not required); `password` length 8–200; `displayName` length 1–256
- Normalization: trim, then `ToUpperInvariant()` on `NormalizedUserName` and `NormalizedEmail`
- Success `201` body: `id`, `userName`, `email`, `displayName` only. Never password, hash, or token
- `400` `{ "error": "..." }` on validation failure
- `409` `{ "error": "...", "field": "userName" }` or `{ "error": "...", "field": "email" }` on collision. If both collide, report `userName` first
- Uniqueness checks use `IgnoreQueryFilters` (unique indexes cover soft-deleted rows)
- Persist: new Guid, hashed password, `IsActive = true`. `CreatedAt`/`UpdatedAt` and null `CreatedBy`/`UpdatedBy` come from `AuditSaveChangesInterceptor` for anonymous requests
- Do **not** write `end_user_sign_in_logs`
- Do **not** add Auth UI wiring, sign-in, authorize, token, rate limiting, email confirmation, password reset, admin CRUD, or a migration
- Do **not** change operator `/api/auth/*`
- EF InMemory does not enforce unique indexes; uniqueness is enforced in the endpoint
- Each registration test uses unique usernames/emails because `IClassFixture<AuthWebApplicationFactory>` shares one in-memory database
- Commit only if the user asks; run `graphify update .` after code changes

## Review Focus

- Valid register returns `201` and stores a hash, not the plaintext — Task 1
- Response has only the four public fields — Task 1
- Short username, bad email, short password, empty display name return `400` — Task 2
- Duplicate username / email return `409` with the named `field` — Task 3
- Soft-deleted username or email still returns `409` — Task 3
- Operator sign-in still works; sign-in logs stay empty after register — Task 3

## File structure

| Path | Role |
|------|------|
| `src/iM.SSO.Api/Features/EndUsers/EndUserDtos.cs` | Register request and `201` response |
| `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpointGroup.cs` | Maps and handles `POST /api/end-users/register` |
| `tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs` | HTTP tests for success, validation, uniqueness |
| `README.md` | Status: registration exists; sign-in does not |

`Program.cs`, `AppDbContext`, entities, and migrations are **not** modified. `MapEndpointGroups` already instantiates every `IEndpointGroup`.

---

### Task 1: Register success path

**Files:**
- Create: `src/iM.SSO.Api/Features/EndUsers/EndUserDtos.cs`
- Create: `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpointGroup.cs`
- Create: `tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs`
- Reference: `src/iM.SSO.Api/Features/Admin/AdminsEndpointGroup.cs` (create + hasher)
- Reference: `src/iM.SSO.Api/Features/Auth/AuthEndpointGroup.cs` (`IEndpointGroup` mapping)

**Interfaces:**
- Consumes: `IEndpointGroup`, `AppDbContext.EndUsers`, `IPasswordHasher<EndUser>`, `AuthWebApplicationFactory`
- Produces: `EndUserRegisterRequest(string? UserName, string? Email, string? Password, string? DisplayName)`; `EndUserRegisterResponse(Guid Id, string UserName, string Email, string DisplayName)`; `EndUsersEndpointGroup` mapping `POST /api/end-users/register`

- [ ] **Step 1: Write the failing tests**

Create `tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

public sealed class EndUserRegistrationTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public EndUserRegistrationTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_success_returns_201_and_stores_password_hash()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "  pat-success  ",
            email = "  Pat.Success@Example.com  ",
            password = "password1",
            displayName = "  Pat Success  ",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Equal(4, root.EnumerateObject().Count());
        Assert.True(Guid.TryParse(root.GetProperty("id").GetString(), out var id));
        Assert.Equal("pat-success", root.GetProperty("userName").GetString());
        Assert.Equal("Pat.Success@Example.com", root.GetProperty("email").GetString());
        Assert.Equal("Pat Success", root.GetProperty("displayName").GetString());
        Assert.False(root.TryGetProperty("password", out _));
        Assert.False(root.TryGetProperty("passwordHash", out _));
        Assert.False(root.TryGetProperty("accessToken", out _));

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<EndUser>>();
        var row = await db.EndUsers.SingleAsync(u => u.Id == id);
        Assert.Equal("pat-success", row.UserName);
        Assert.Equal("PAT-SUCCESS", row.NormalizedUserName);
        Assert.Equal("Pat.Success@Example.com", row.Email);
        Assert.Equal("PAT.SUCCESS@EXAMPLE.COM", row.NormalizedEmail);
        Assert.Equal("Pat Success", row.DisplayName);
        Assert.True(row.IsActive);
        Assert.NotEqual("password1", row.PasswordHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            hasher.VerifyHashedPassword(row, row.PasswordHash, "password1"));
        Assert.Equal(0, await db.EndUserSignInLogs.CountAsync());
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserRegistrationTests.Register_success --nologo`

Expected: FAIL (404, because `/api/end-users/register` is not mapped)

- [ ] **Step 3: Write DTOs and the success-path endpoint**

Create `src/iM.SSO.Api/Features/EndUsers/EndUserDtos.cs`:

```csharp
namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserRegisterRequest(
    string? UserName,
    string? Email,
    string? Password,
    string? DisplayName);

public sealed record EndUserRegisterResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);
```

Create `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpointGroup.cs`:

```csharp
using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.EndUsers;

public sealed class EndUsersEndpointGroup : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/end-users").WithTags("EndUsers");

        group.MapPost("/register", RegisterAsync)
            .WithName("RegisterEndUser")
            .WithSummary("Register a department end-user")
            .WithDescription(
                "Creates an end-user account. Anonymous. Returns id, username, email, and display name. " +
                "Does not sign in or issue tokens. 400 if the payload is invalid. 409 if username or email is taken.")
            .AllowAnonymous()
            .Produces<EndUserRegisterResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> RegisterAsync(
        [FromBody] EndUserRegisterRequest request,
        AppDbContext db,
        IPasswordHasher<EndUser> hasher,
        CancellationToken cancellationToken)
    {
        var userName = request.UserName?.Trim() ?? string.Empty;
        var email = request.Email?.Trim() ?? string.Empty;
        var password = request.Password?.Trim() ?? string.Empty;
        var displayName = request.DisplayName?.Trim() ?? string.Empty;

        if (!IsValid(userName, email, password, displayName))
        {
            return Results.BadRequest(new { error = "Invalid registration payload." });
        }

        var normalizedUserName = userName.ToUpperInvariant();
        var normalizedEmail = email.ToUpperInvariant();

        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedUserName == normalizedUserName, cancellationToken))
        {
            return Results.Conflict(new { error = "Username already exists.", field = "userName" });
        }

        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return Results.Conflict(new { error = "Email already exists.", field = "email" });
        }

        var user = new EndUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = normalizedUserName,
            Email = email,
            NormalizedEmail = normalizedEmail,
            DisplayName = displayName,
            IsActive = true,
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.EndUsers.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        return Results.Json(
            new EndUserRegisterResponse(user.Id, user.UserName, user.Email, user.DisplayName),
            statusCode: StatusCodes.Status201Created);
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

Task 1 tests only the success path. Validation and uniqueness helpers may already be present so later tasks only add tests.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserRegistrationTests.Register_success --nologo`

Expected: PASS

- [ ] **Step 5: Update graphify and commit** (commit only if the user asks)

```bash
graphify update .
git add src/iM.SSO.Api/Features/EndUsers tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs
git commit -m "$(cat <<'EOF'
Add public end-user registration that stores a hashed password.

EOF
)"
```

---

### Task 2: Validation returns 400

**Files:**
- Modify: `tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs`
- Modify: `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpointGroup.cs` only if Task 1 left validation incomplete

**Interfaces:**
- Consumes: `POST /api/end-users/register`, `EndUserRegisterRequest`
- Produces: `400` `{ "error": "Invalid registration payload." }` for invalid trimmed input

- [ ] **Step 1: Write the failing tests**

Add these methods to `EndUserRegistrationTests`:

```csharp
    [Theory]
    [InlineData("ab", "valid.user@example.com", "password1", "Name")]
    [InlineData("valid-user", "not-an-email", "password1", "Name")]
    [InlineData("valid-user", "valid.user@example.com", "short", "Name")]
    [InlineData("valid-user", "valid.user@example.com", "password1", "")]
    [InlineData("valid-user", "has space@example.com", "password1", "Name")]
    [InlineData("valid-user", "two@@example.com", "password1", "Name")]
    public async Task Register_invalid_payload_returns_400(
        string userName,
        string email,
        string password,
        string displayName)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName,
            email,
            password,
            displayName,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("Invalid registration payload.", doc.RootElement.GetProperty("error").GetString());
    }
```

- [ ] **Step 2: Run tests to verify they fail** (only if Task 1 omitted validation)

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserRegistrationTests.Register_invalid --nologo`

Expected: FAIL if validation is missing; PASS if Task 1 already implemented `IsValid`. If they already pass, continue.

- [ ] **Step 3: Implement validation if needed**

If Step 2 failed, make `RegisterAsync` reject invalid input with:

```csharp
        if (!IsValid(userName, email, password, displayName))
        {
            return Results.BadRequest(new { error = "Invalid registration payload." });
        }
```

and keep `IsValid` / `LooksLikeEmail` exactly as in Task 1 Step 3.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserRegistrationTests --nologo`

Expected: PASS (success + validation)

- [ ] **Step 5: Update graphify and commit** (commit only if the user asks)

```bash
graphify update .
git add tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs src/iM.SSO.Api/Features/EndUsers
git commit -m "$(cat <<'EOF'
Reject invalid end-user registration payloads with 400.

EOF
)"
```

---

### Task 3: Uniqueness, soft-delete, README, regression

**Files:**
- Modify: `tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs`
- Modify: `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpointGroup.cs` only if uniqueness is incomplete
- Modify: `README.md` (End-users section)

**Interfaces:**
- Consumes: `POST /api/end-users/register`; `EndUser.SoftDelete`; `POST /api/auth/sign-in`
- Produces: `409` bodies with `field`; README status line

- [ ] **Step 1: Write the failing tests**

Add to `EndUserRegistrationTests`:

```csharp
    [Fact]
    public async Task Register_duplicate_username_returns_409()
    {
        var client = _factory.CreateClient();
        var first = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "dup-user",
            email = "dup-user-1@example.com",
            password = "password1",
            displayName = "Dup User",
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "DUP-USER",
            email = "dup-user-2@example.com",
            password = "password1",
            displayName = "Dup User Two",
        });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await second.Content.ReadAsStreamAsync());
        Assert.Equal("Username already exists.", doc.RootElement.GetProperty("error").GetString());
        Assert.Equal("userName", doc.RootElement.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Register_duplicate_email_returns_409()
    {
        var client = _factory.CreateClient();
        var first = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "dup-email-1",
            email = "dup.email@example.com",
            password = "password1",
            displayName = "Dup Email",
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "dup-email-2",
            email = "DUP.EMAIL@EXAMPLE.COM",
            password = "password1",
            displayName = "Dup Email Two",
        });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await second.Content.ReadAsStreamAsync());
        Assert.Equal("Email already exists.", doc.RootElement.GetProperty("error").GetString());
        Assert.Equal("email", doc.RootElement.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Register_soft_deleted_username_returns_409()
    {
        var client = _factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "gone-user",
            email = "gone-user@example.com",
            password = "password1",
            displayName = "Gone User",
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await created.Content.ReadAsStreamAsync());
        var id = Guid.Parse(createdDoc.RootElement.GetProperty("id").GetString()!);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.IgnoreQueryFilters().SingleAsync(u => u.Id == id);
            row.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
            await db.SaveChangesAsync();
        }

        var again = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "gone-user",
            email = "gone-user-new@example.com",
            password = "password1",
            displayName = "Gone User Again",
        });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await again.Content.ReadAsStreamAsync());
        Assert.Equal("userName", doc.RootElement.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Register_soft_deleted_email_returns_409()
    {
        var client = _factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "gone-email",
            email = "gone.email@example.com",
            password = "password1",
            displayName = "Gone Email",
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await created.Content.ReadAsStreamAsync());
        var id = Guid.Parse(createdDoc.RootElement.GetProperty("id").GetString()!);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.IgnoreQueryFilters().SingleAsync(u => u.Id == id);
            row.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
            await db.SaveChangesAsync();
        }

        var again = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "gone-email-new",
            email = "gone.email@example.com",
            password = "password1",
            displayName = "Gone Email Again",
        });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await again.Content.ReadAsStreamAsync());
        Assert.Equal("email", doc.RootElement.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Register_does_not_break_operator_sign_in()
    {
        var client = _factory.CreateClient();
        var register = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "still-operator",
            email = "still-operator@example.com",
            password = "password1",
            displayName = "Still Operator",
        });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var signIn = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
    }
```

- [ ] **Step 2: Run tests to verify they fail** (only if uniqueness is missing)

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserRegistrationTests --nologo`

Expected: FAIL on the new `409` tests if uniqueness was omitted; otherwise PASS those tests and continue to README.

- [ ] **Step 3: Implement uniqueness if needed, then update README**

If uniqueness is missing, add the `IgnoreQueryFilters` checks from Task 1 Step 3, username first, then email.

Replace the README End-users bullet:

```markdown
### End-users

- Tables `end_users` and `end_user_sign_in_logs` exist. No seed. `POST /api/end-users/register` creates an end-user. End-user sign-in is not implemented yet. Operators stay on `/api/auth/*`. Auth UI remains mock.
```

- [ ] **Step 4: Run the full API suite**

Run:

```bash
dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --nologo
```

Expected: PASS all tests, including `EndUserTablesTests`, `AuthEndpointsTests`, and `EndUserRegistrationTests`.

- [ ] **Step 5: Update graphify and commit** (commit only if the user asks)

```bash
graphify update .
git add tests/iM.SSO.Api.Tests/EndUserRegistrationTests.cs \
  src/iM.SSO.Api/Features/EndUsers \
  README.md
git commit -m "$(cat <<'EOF'
Reject duplicate end-user usernames and emails, including soft-deleted rows.

EOF
)"
```

---

## Self-review (plan vs spec)

| Spec item | Task |
|-----------|------|
| `POST /api/end-users/register` | 1 |
| Trim + validation rules | 1–2 |
| `201` with four public fields | 1 |
| Hash stored, not plaintext | 1 |
| `400` `{ error }` | 2 |
| `409` with `field` | 3 |
| Soft-deleted uniqueness via `IgnoreQueryFilters` | 3 |
| Username collision reported before email | 1 / 3 |
| No sign-in log write | 1 |
| Operator sign-in unchanged | 3 |
| README | 3 |
| No Auth UI, tokens, migration, rate limit | global constraints |
