# End-user Sign-in Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add public `POST /api/end-users/sign-in` so a registered end-user can sign in with username or email and password, with each attempt by an existing end-user written to `end_user_sign_in_logs`.

**Architecture:** One-file vertical slice `Features/EndUsers/SignIn.cs` (request, validator, response, handler, endpoint), mapped by the existing `EndUsersEndpoints` group and registered in `FeatureServiceExtensions`. The handler looks up the end-user, checks the client, account state, and password in that order, and writes the log row itself. No token is issued.

**Tech Stack:** .NET 10 Minimal APIs, EF Core (InMemory in tests), FluentValidation via `ValidationEndpointFilter<T>`, `IPasswordHasher<EndUser>`, xUnit + `AuthWebApplicationFactory`, Orval for the Angular client

**Spec:** `docs/superpowers/specs/2026-12-18-end-user-sign-in-design.md`

## Global Constraints

- Endpoint: `POST /api/end-users/sign-in`. Tag `EndUsers`. Anonymous. No JWT
- Request JSON camelCase: `clientId`, `login`, `password`
- Trim all three fields, including `password`, before validation and use
- Validation: `clientId` length 1–128 after trim; `login` and `password` non-empty after trim. Failure → `400` `{ "error": "Invalid sign-in payload." }`, no log row
- `login` normalization: trim, then `ToUpperInvariant()`. Match `NormalizedUserName` first, then `NormalizedEmail`
- Soft-delete query filter stays on; a soft-deleted end-user counts as not found
- Check order: no end-user → `401`, no log; client missing/disabled/soft-deleted → `unknown_client`; `IsActive = false` → `inactive`; password fails → `bad_password`; else success
- Client match: exact `ApplicationClient.ClientId == trimmed clientId` and `IsEnabled`
- `PasswordVerificationResult.SuccessRehashNeeded` counts as success; no rehash
- Every failure: `401` body exactly `{ "error": "Invalid credentials." }`
- Success: `200` body exactly `id`, `userName`, `email`, `displayName`. Never password, hash, or token
- Log row: new Guid `Id`, `OccurredAt = DateTimeOffset.UtcNow`, `EndUserId`, trimmed `ClientId` as sent, `IpAddress` from `HttpContext.Connection.RemoteIpAddress` (IPv4-mapped → IPv4; null → `unknown`), `Succeeded`, `FailureReason` (null on success)
- Sign-in does not modify the `EndUser` row
- Type names use the `EndUser` prefix: `EndUserSignInRequest`, `EndUserSignInValidator`, `EndUserSignInResponse`, `EndUserSignInHandler`, `EndUserSignInEndpoint`
- Do **not** add Auth UI wiring, authorize, `token_id`, `method`, redirect, codes, tokens, rate limiting, lockout, admin CRUD, or a migration
- Do **not** change operator `/api/auth/*`
- Tests share one InMemory database per test class; every test uses unique usernames, emails, and client ids
- Commit only if the user asks; run `graphify update .` after code changes

## Review Focus

- Username sign-in returns `200` with only the four public fields and writes one success log — Task 1
- Email sign-in and a password with surrounding spaces both succeed — Task 1
- Each failure reason is logged with the right code and returns the identical `401` body — Task 2
- Unknown login, soft-deleted end-user, and invalid payload write no log row — Task 2
- Operator sign-in unchanged; README and generated client updated — Task 3

## File structure

| Path | Role |
|------|------|
| `src/iM.SSO.Api/Features/EndUsers/SignIn.cs` | Request, validator, response, handler, endpoint for `POST /api/end-users/sign-in` |
| `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpoints.cs` | Maps `EndUserSignInEndpoint` next to `RegisterEndpoint` |
| `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs` | Registers `EndUserSignInHandler` |
| `tests/iM.SSO.Api.Tests/EndUserSignInTests.cs` | HTTP tests for success, failures, logs |
| `README.md` | Status: end-user sign-in exists; authorize and tokens do not |
| `src/iM.SSO.Web/openapi/openapi.json` + `src/iM.SSO.Web/src/app/api/generated/**` | Regenerated OpenAPI document and Angular client |

`Program.cs`, `AppDbContext`, entities, configurations, and migrations are **not** modified.

---

### Task 1: Sign-in slice and success path

**Files:**
- Create: `src/iM.SSO.Api/Features/EndUsers/SignIn.cs`
- Modify: `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpoints.cs`
- Modify: `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs` (add one registration after `services.AddScoped<RegisterHandler>();`)
- Create: `tests/iM.SSO.Api.Tests/EndUserSignInTests.cs`
- Reference: `src/iM.SSO.Api/Features/EndUsers/Register.cs` (one-file slice, validator style, `[FromBody]`)

**Interfaces:**
- Consumes: `AppDbContext.EndUsers`, `AppDbContext.ApplicationClients`, `AppDbContext.EndUserSignInLogs`, `IPasswordHasher<EndUser>`, `ValidationEndpointFilter<T>`, `POST /api/end-users/register`
- Produces: `EndUserSignInRequest(string? ClientId, string? Login, string? Password)`; `EndUserSignInResponse(Guid Id, string UserName, string Email, string DisplayName)`; `EndUserSignInHandler.HandleAsync(EndUserSignInRequest request, IPAddress? remoteIp, CancellationToken cancellationToken) : Task<EndUserSignInResponse?>`; `EndUserSignInEndpoint.Map(RouteGroupBuilder group)`; test helpers `RegisterAsync`, `SeedClientAsync`, `LogsForAsync`, `TotalLogsAsync`, `AssertInvalidCredentialsAsync`, `Tag()`

The handler in this task already contains the full check order from the spec. Task 2 adds the tests that cover the failure branches.

- [ ] **Step 1: Write the failing tests**

Create `tests/iM.SSO.Api.Tests/EndUserSignInTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

public sealed class EndUserSignInTests : IClassFixture<AuthWebApplicationFactory>
{
    private const string SignInUrl = "/api/end-users/sign-in";
    private readonly AuthWebApplicationFactory _factory;

    public EndUserSignInTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Sign_in_by_username_returns_200_profile_and_logs_success()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-user-{tag}", $"si-user-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId = $"  {clientId}  ",
            login = $"  SI-USER-{tag.ToUpperInvariant()}  ",
            password = "password1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Equal(4, root.EnumerateObject().Count());
        Assert.Equal(id, Guid.Parse(root.GetProperty("id").GetString()!));
        Assert.Equal($"si-user-{tag}", root.GetProperty("userName").GetString());
        Assert.Equal($"si-user-{tag}@example.com", root.GetProperty("email").GetString());
        Assert.Equal("Sign In User", root.GetProperty("displayName").GetString());

        var log = Assert.Single(await LogsForAsync(id));
        Assert.True(log.Succeeded);
        Assert.Null(log.FailureReason);
        Assert.Equal(clientId, log.ClientId);
        Assert.False(string.IsNullOrWhiteSpace(log.IpAddress));
        Assert.True(log.OccurredAt > DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task Sign_in_by_email_returns_200()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-mail-{tag}", $"si-mail-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"SI-MAIL-{tag.ToUpperInvariant()}@EXAMPLE.COM",
            password = "password1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(id, Guid.Parse(doc.RootElement.GetProperty("id").GetString()!));
    }

    [Fact]
    public async Task Sign_in_trims_password_like_registration()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-trim-{tag}", $"si-trim-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"si-trim-{tag}",
            password = "  password1  ",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static string Tag() => Guid.NewGuid().ToString("N")[..8];

    private static async Task<Guid> RegisterAsync(HttpClient client, string userName, string email)
    {
        var response = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName,
            email,
            password = "password1",
            displayName = "Sign In User",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return Guid.Parse(doc.RootElement.GetProperty("id").GetString()!);
    }

    private async Task<string> SeedClientAsync(bool isEnabled = true)
    {
        var clientId = $"si-client-{Tag()}";
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.ApplicationClients.Add(new ApplicationClient
        {
            Id = Guid.NewGuid(),
            ClientId = clientId,
            Name = clientId,
            ClientSecretHash = "hash",
            IsEnabled = isEnabled,
        });
        await db.SaveChangesAsync();
        return clientId;
    }

    private async Task<List<EndUserSignInLog>> LogsForAsync(Guid endUserId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserSignInLogs.AsNoTracking()
            .Where(x => x.EndUserId == endUserId)
            .ToListAsync();
    }

    private async Task<int> TotalLogsAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserSignInLogs.CountAsync();
    }

    private static async Task AssertInvalidCredentialsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Single(root.EnumerateObject());
        Assert.Equal("Invalid credentials.", root.GetProperty("error").GetString());
    }
}
```

`TotalLogsAsync` and `AssertInvalidCredentialsAsync` are used in Task 2.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserSignInTests --nologo`
Expected: 3 tests FAIL with `Assert.Equal() Failure` — expected `OK`, actual `NotFound` (route does not exist yet).

- [ ] **Step 3: Create the slice**

Create `src/iM.SSO.Api/Features/EndUsers/SignIn.cs`:

```csharp
using System.Net;
using FluentValidation;
using iM.SSO.Api.Infrastructure;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserSignInRequest(
    string? ClientId,
    string? Login,
    string? Password);

public sealed class EndUserSignInValidator : AbstractValidator<EndUserSignInRequest>
{
    private const string InvalidPayload = "Invalid sign-in payload.";

    public EndUserSignInValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            var clientId = request.ClientId?.Trim() ?? string.Empty;
            var login = request.Login?.Trim() ?? string.Empty;
            var password = request.Password?.Trim() ?? string.Empty;

            if (clientId.Length is < 1 or > 128 || login.Length == 0 || password.Length == 0)
            {
                context.AddFailure(InvalidPayload);
            }
        });
    }
}

public sealed record EndUserSignInResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);

public sealed class EndUserSignInHandler(
    AppDbContext db,
    IPasswordHasher<EndUser> hasher)
{
    public async Task<EndUserSignInResponse?> HandleAsync(
        EndUserSignInRequest request,
        IPAddress? remoteIp,
        CancellationToken cancellationToken)
    {
        var clientId = request.ClientId?.Trim() ?? string.Empty;
        var normalizedLogin = (request.Login?.Trim() ?? string.Empty).ToUpperInvariant();
        var password = request.Password?.Trim() ?? string.Empty;

        var user = await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedUserName == normalizedLogin, cancellationToken)
                   ?? await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedLogin, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var failureReason = await GetFailureReasonAsync(user, clientId, password, cancellationToken);

        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow,
            EndUserId = user.Id,
            ClientId = clientId,
            IpAddress = FormatIp(remoteIp),
            Succeeded = failureReason is null,
            FailureReason = failureReason,
        });
        await db.SaveChangesAsync(cancellationToken);

        return failureReason is null
            ? new EndUserSignInResponse(user.Id, user.UserName, user.Email, user.DisplayName)
            : null;
    }

    private async Task<string?> GetFailureReasonAsync(
        EndUser user,
        string clientId,
        string password,
        CancellationToken cancellationToken)
    {
        if (!await db.ApplicationClients.AnyAsync(c => c.ClientId == clientId && c.IsEnabled, cancellationToken))
        {
            return "unknown_client";
        }

        if (!user.IsActive)
        {
            return "inactive";
        }

        return hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed
            ? "bad_password"
            : null;
    }

    private static string FormatIp(IPAddress? ip)
    {
        if (ip is null)
        {
            return "unknown";
        }

        return (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();
    }
}

public static class EndUserSignInEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-in", HandleAsync)
            .WithName("SignInEndUser")
            .WithSummary("End-user sign-in with username or email")
            .WithDescription(
                "Checks an end-user's username or email and password for a registered client. Anonymous. " +
                "Returns id, username, email, and display name. Does not issue tokens. " +
                "400 if the payload is invalid. 401 with one generic error for every failed attempt.")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationEndpointFilter<EndUserSignInRequest>>()
            .Produces<EndUserSignInResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] EndUserSignInRequest request,
        EndUserSignInHandler handler,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(request, httpContext.Connection.RemoteIpAddress, cancellationToken);
        return response is null
            ? Results.Json(new { error = "Invalid credentials." }, statusCode: StatusCodes.Status401Unauthorized)
            : Results.Ok(response);
    }
}
```

- [ ] **Step 4: Map the endpoint**

Replace `src/iM.SSO.Api/Features/EndUsers/EndUsersEndpoints.cs` with:

```csharp
using iM.SSO.Api.Common.Extensions;

namespace iM.SSO.Api.Features.EndUsers;

public sealed class EndUsersEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/end-users").WithTags("EndUsers");
        RegisterEndpoint.Map(group);
        EndUserSignInEndpoint.Map(group);
    }
}
```

- [ ] **Step 5: Register the handler**

In `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs`, replace:

```csharp
        services.AddScoped<RegisterHandler>();
```

with:

```csharp
        services.AddScoped<RegisterHandler>();
        services.AddScoped<EndUserSignInHandler>();
```

- [ ] **Step 6: Run tests to verify they pass**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserSignInTests --nologo`
Expected: 3 passed, 0 failed.

- [ ] **Step 7: Update graph**

Run: `graphify update .`

- [ ] **Step 8: Commit (only if the user asked)**

```bash
git add src/iM.SSO.Api/Features/EndUsers/SignIn.cs src/iM.SSO.Api/Features/EndUsers/EndUsersEndpoints.cs src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs tests/iM.SSO.Api.Tests/EndUserSignInTests.cs
git commit -m "Add end-user sign-in by username or email that logs each attempt."
```

---

### Task 2: Failure reasons, generic 401, and no-log cases

**Files:**
- Modify: `tests/iM.SSO.Api.Tests/EndUserSignInTests.cs` (add test methods inside the class, above the `Tag()` helper)
- Modify only if a test fails: `src/iM.SSO.Api/Features/EndUsers/SignIn.cs`

**Interfaces:**
- Consumes: from Task 1 — `RegisterAsync(HttpClient, string userName, string email) : Task<Guid>`, `SeedClientAsync(bool isEnabled = true) : Task<string>`, `LogsForAsync(Guid) : Task<List<EndUserSignInLog>>`, `TotalLogsAsync() : Task<int>`, `AssertInvalidCredentialsAsync(HttpResponseMessage) : Task`, `Tag() : string`, constant `SignInUrl`
- Produces: test coverage only

Task 1 already implemented the full check order, so these tests are expected to pass on the first run. If any fails, fix `SignIn.cs` to match the Global Constraints, not the test.

- [ ] **Step 1: Add the tests**

Add to `EndUserSignInTests`:

```csharp
    [Fact]
    public async Task Wrong_password_returns_401_and_logs_bad_password()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-bad-{tag}", $"si-bad-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"si-bad-{tag}",
            password = "wrong-password",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("bad_password", log.FailureReason);
        Assert.Equal(clientId, log.ClientId);
    }

    [Fact]
    public async Task Inactive_end_user_returns_401_and_logs_inactive()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-off-{tag}", $"si-off-{tag}@example.com");
        var clientId = await SeedClientAsync();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.SingleAsync(u => u.Id == id);
            row.IsActive = false;
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"si-off-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("inactive", log.FailureReason);
    }

    [Fact]
    public async Task Unknown_client_returns_401_and_logs_unknown_client()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-nocl-{tag}", $"si-nocl-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId = $"no-such-client-{tag}",
            login = $"si-nocl-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("unknown_client", log.FailureReason);
        Assert.Equal($"no-such-client-{tag}", log.ClientId);
    }

    [Fact]
    public async Task Disabled_client_returns_401_and_logs_unknown_client()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-dis-{tag}", $"si-dis-{tag}@example.com");
        var clientId = await SeedClientAsync(isEnabled: false);

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"si-dis-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.Equal("unknown_client", log.FailureReason);
    }

    [Fact]
    public async Task Unknown_login_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var clientId = await SeedClientAsync();
        var before = await TotalLogsAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"nobody-{Tag()}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Equal(before, await TotalLogsAsync());
    }

    [Fact]
    public async Task Soft_deleted_end_user_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-gone-{tag}", $"si-gone-{tag}@example.com");
        var clientId = await SeedClientAsync();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.SingleAsync(u => u.Id == id);
            row.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"si-gone-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Empty(await LogsForAsync(id));
    }

    [Theory]
    [InlineData("", "someone", "password1")]
    [InlineData("   ", "someone", "password1")]
    [InlineData("client", "", "password1")]
    [InlineData("client", "someone", "")]
    [InlineData("client", "someone", "   ")]
    public async Task Invalid_payload_returns_400_and_writes_no_log(string clientId, string login, string password)
    {
        var client = _factory.CreateClient();
        var before = await TotalLogsAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new { clientId, login, password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("Invalid sign-in payload.", doc.RootElement.GetProperty("error").GetString());
        Assert.Equal(before, await TotalLogsAsync());
    }

    [Fact]
    public async Task Client_id_longer_than_128_returns_400()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId = new string('c', 129),
            login = "someone",
            password = "password1",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
```

- [ ] **Step 2: Run the sign-in tests**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserSignInTests --nologo`
Expected: 15 passed, 0 failed (3 from Task 1, 12 new including 5 theory cases). If any fails, fix `SignIn.cs` to match the Global Constraints and re-run.

- [ ] **Step 3: Update graph**

Run: `graphify update .`

- [ ] **Step 4: Commit (only if the user asked)**

```bash
git add tests/iM.SSO.Api.Tests/EndUserSignInTests.cs src/iM.SSO.Api/Features/EndUsers/SignIn.cs
git commit -m "Cover end-user sign-in failure reasons and no-log cases."
```

---

### Task 3: Operator regression, README, generated client, full suite

**Files:**
- Modify: `tests/iM.SSO.Api.Tests/EndUserSignInTests.cs` (one test)
- Modify: `README.md` (End-users section)
- Regenerate: `src/iM.SSO.Web/openapi/openapi.json`, `src/iM.SSO.Web/src/app/api/generated/**`

**Interfaces:**
- Consumes: from Task 1 — `RegisterAsync`, `SeedClientAsync`, `Tag()`, `SignInUrl`; npm script `api:generate` in `src/iM.SSO.Web/package.json`
- Produces: documentation and generated client only

- [ ] **Step 1: Add the operator regression test**

Add to `EndUserSignInTests`, above the `Tag()` helper:

```csharp
    [Fact]
    public async Task End_user_sign_in_does_not_break_operator_sign_in()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-op-{tag}", $"si-op-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var endUser = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"si-op-{tag}",
            password = "password1",
        });
        Assert.Equal(HttpStatusCode.OK, endUser.StatusCode);

        var operatorSignIn = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        Assert.Equal(HttpStatusCode.OK, operatorSignIn.StatusCode);
    }
```

- [ ] **Step 2: Run the sign-in tests**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserSignInTests --nologo`
Expected: 16 passed, 0 failed.

- [ ] **Step 3: Update README**

In `README.md`, replace:

```markdown
- Tables `end_users` and `end_user_sign_in_logs` exist. No seed. `POST /api/end-users/register` creates an end-user. End-user sign-in is not implemented yet. Operators stay on `/api/auth/*`. Auth UI remains mock.
```

with:

```markdown
- Tables `end_users` and `end_user_sign_in_logs` exist. No seed. `POST /api/end-users/register` creates an end-user.
- `POST /api/end-users/sign-in` `{ clientId, login, password }` → `{ id, userName, email, displayName }`. `login` is username or email. `clientId` must be a registered, enabled client. Every failure returns `401` `{ "error": "Invalid credentials." }`. Each attempt by an existing end-user writes `end_user_sign_in_logs` (`unknown_client`, `inactive`, `bad_password`, or success). No tokens yet.
- Authorize (`client_id`, `token_id`, `method`), redirect, and code exchange are not implemented yet. Operators stay on `/api/auth/*`. Auth UI remains mock.
```

- [ ] **Step 4: Regenerate OpenAPI and the Angular client**

Run:

```bash
cd src/iM.SSO.Web && npm run api:generate && cd ../..
```

Expected: `src/iM.SSO.Web/openapi/openapi.json` gains path `/api/end-users/sign-in` and schemas `EndUserSignInRequest` and `EndUserSignInResponse`; Orval writes the matching method and models under `src/iM.SSO.Web/src/app/api/generated/`. Check with:

```bash
grep -c "end-users/sign-in\|EndUserSignInRequest\|EndUserSignInResponse" src/iM.SSO.Web/openapi/openapi.json
git status --short src/iM.SSO.Web
```

Expected: count ≥ 3; only `openapi.json` and files under `src/app/api/generated/` changed.

- [ ] **Step 5: Run the full API suite**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --nologo`
Expected: all tests pass (previous 73 plus 16 new = 89).

The OpenAPI export test rewrites `src/iM.SSO.Web/openapi/openapi.json` during the suite. After the run, `git diff --stat src/iM.SSO.Web/openapi/openapi.json` should show no change beyond Step 4.

- [ ] **Step 6: Update graph**

Run: `graphify update .`

- [ ] **Step 7: Commit (only if the user asked)**

```bash
git add tests/iM.SSO.Api.Tests/EndUserSignInTests.cs README.md src/iM.SSO.Web/openapi/openapi.json src/iM.SSO.Web/src/app/api/generated
git commit -m "Document end-user sign-in and regenerate the Angular API client."
```
