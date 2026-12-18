# End-user Sign-in with Optional Client and Authorization Code — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make `clientId` optional on `POST /api/end-users/sign-in`. Without a client, sign-in returns the profile as today. With a client, it validates `clientId` and `redirectUri`, stores a hashed single-use 5-minute authorization code, and returns `redirectUrl` with `code` and optional `state`.

**Architecture:** Schema first (new `EndUserAuthorizationCode` entity, nullable log `ClientId`, one migration), then extend the existing one-file slice `Features/EndUsers/SignIn.cs`. The handler writes the log row and, on client success, the code row in one `SaveChanges`.

**Tech Stack:** .NET 10 Minimal APIs, EF Core (Npgsql migrations, InMemory in tests), FluentValidation via `ValidationEndpointFilter<T>`, `IPasswordHasher<EndUser>`, `TokenHasher`, `QueryHelpers`, xUnit + `AuthWebApplicationFactory`, Orval

**Spec:** `docs/superpowers/specs/2026-12-18-end-user-sign-in-client-code-design.md`

## Global Constraints

- Endpoint stays `POST /api/end-users/sign-in`, tag `EndUsers`, anonymous, operation name `SignInEndUser`
- Request JSON camelCase: `login`, `password`, `clientId`, `redirectUri`, `state`
- `login`, `password`, `clientId`, `redirectUri` are trimmed; `state` is passed through unchanged (not trimmed). Blank `clientId` / `redirectUri` and empty `state` count as not sent
- Validation → `400` `{ "error": "Invalid sign-in payload." }`, no log, no code: `login` or `password` blank; `clientId` > 128; `redirectUri` > 2048; `state` > 512; exactly one of `clientId` / `redirectUri` sent; `state` sent without `clientId`
- Login lookup: trim + `ToUpperInvariant()`; `NormalizedUserName` first, then `NormalizedEmail`; soft-deleted end-user = not found
- Check order: no end-user → `401`, no log; [with client] client missing/disabled/soft-deleted → `unknown_client`; [with client] `redirectUri` not an ordinal exact match of one of `ApplicationClient.RedirectUris` → `invalid_redirect_uri`; `IsActive = false` → `inactive`; password `Failed` → `bad_password`; else success (`SuccessRehashNeeded` = success, no rehash)
- Every failure: `401` body exactly `{ "error": "Invalid credentials." }`
- Success without client: body exactly `id`, `userName`, `email`, `displayName` (`redirectUrl` omitted, not null)
- Success with client: same four fields plus `redirectUrl` = matched URI + `code` (+ `state` if sent) via `QueryHelpers.AddQueryString`, keeping any existing query
- Code: `TokenHasher.GenerateAuthorizationCode()` = 32 random bytes, base64url no padding (43 chars). Stored only as `TokenHasher.Hash(code)`. `ExpiresAt = CreatedAt + 5 minutes`. `ConsumedAt = null`. Saved in the same `SaveChanges` as the log row. Never created on any failure
- Table `end_user_authorization_codes`: `Id` PK; `CodeHash` varchar(128) required unique; `EndUserId` required FK → `end_users` `Restrict`, indexed; `ClientId` varchar(128) required; `RedirectUri` varchar(2048) required; `CreatedAt`, `ExpiresAt` required; `ConsumedAt` nullable. Plain entity, not `EntityBase`
- Log row: `ClientId` = trimmed `clientId` as sent, or `null` when no client. Rest unchanged (`OccurredAt = DateTimeOffset.UtcNow`, IP formatting unchanged)
- Sign-in does not modify the `EndUser` row
- Do **not** add code exchange, tokens, `token_id`, `method`, PKCE, session cookies, Auth UI wiring, rate limiting, or lockout. Do **not** change operator `/api/auth/*` or admin clients endpoints
- Tests share one InMemory database per test class; every test uses unique usernames, emails, and client ids
- Commit only if the user asks; run `graphify update .` after code changes

## Review Focus

- Migration only alters `end_user_sign_in_logs.ClientId` to nullable and creates `end_user_authorization_codes` — Task 1
- Code entity model matches the table spec; `GenerateAuthorizationCode` output shape — Task 1
- No-client sign-in returns exactly four fields and logs `ClientId = null` — Task 2
- Client sign-in returns a `redirectUrl` whose `code` hashes to the stored row; `state` handling; existing query kept — Task 2
- Unregistered redirect URI and every other failure issue no code — Task 2
- README and generated client updated; full suite green — Task 3

## File structure

| Path | Role |
|------|------|
| `src/iM.SSO.Infrastructure/Persistence/Entities/EndUserAuthorizationCode.cs` | New entity |
| `src/iM.SSO.Infrastructure/Persistence/Configurations/EndUserAuthorizationCodeConfiguration.cs` | New table mapping |
| `src/iM.SSO.Infrastructure/Persistence/Entities/EndUserSignInLog.cs` | `ClientId` → `string?` |
| `src/iM.SSO.Infrastructure/Persistence/Configurations/EndUserSignInLogConfiguration.cs` | `ClientId` no longer required |
| `src/iM.SSO.Infrastructure/Persistence/AppDbContext.cs` | `EndUserAuthorizationCodes` DbSet |
| `src/iM.SSO.Infrastructure/Security/TokenHasher.cs` | `GenerateAuthorizationCode()` |
| `src/iM.SSO.Infrastructure/Persistence/Migrations/<ts>_AddEndUserAuthorizationCodes*.cs` + snapshot | Generated by `dotnet ef` |
| `src/iM.SSO.Api/Features/EndUsers/SignIn.cs` | Optional client, redirect check, code, `redirectUrl` |
| `tests/iM.SSO.Api.Tests/EndUserTablesTests.cs` | Model tests for code table and nullable log client |
| `tests/iM.SSO.Api.Tests/TokenHasherTests.cs` | New: code generator shape |
| `tests/iM.SSO.Api.Tests/MigratorSmokeTests.cs` | Expected migration list |
| `tests/iM.SSO.Api.Tests/EndUserSignInTests.cs` | Rewritten for the new contract |
| `README.md` | End-users status |
| `src/iM.SSO.Web/openapi/openapi.json` + `src/iM.SSO.Web/src/app/api/generated/**` | Regenerated |

---

### Task 1: Schema — authorization code table, nullable log client, code generator

**Files:**
- Create: `src/iM.SSO.Infrastructure/Persistence/Entities/EndUserAuthorizationCode.cs`
- Create: `src/iM.SSO.Infrastructure/Persistence/Configurations/EndUserAuthorizationCodeConfiguration.cs`
- Modify: `src/iM.SSO.Infrastructure/Persistence/Entities/EndUserSignInLog.cs`
- Modify: `src/iM.SSO.Infrastructure/Persistence/Configurations/EndUserSignInLogConfiguration.cs`
- Modify: `src/iM.SSO.Infrastructure/Persistence/AppDbContext.cs`
- Modify: `src/iM.SSO.Infrastructure/Security/TokenHasher.cs`
- Generate: migration `AddEndUserAuthorizationCodes` + updated `AppDbContextModelSnapshot.cs`
- Modify: `tests/iM.SSO.Api.Tests/EndUserTablesTests.cs`, `tests/iM.SSO.Api.Tests/MigratorSmokeTests.cs`
- Create: `tests/iM.SSO.Api.Tests/TokenHasherTests.cs`
- Reference: `OperatorRefreshTokenConfiguration.cs`, `EndUserSignInLogConfiguration.cs`

**Interfaces:**
- Produces: `EndUserAuthorizationCode { Guid Id; string CodeHash; Guid EndUserId; string ClientId; string RedirectUri; DateTimeOffset CreatedAt; DateTimeOffset ExpiresAt; DateTimeOffset? ConsumedAt }`; `AppDbContext.EndUserAuthorizationCodes`; `EndUserSignInLog.ClientId : string?`; `TokenHasher.GenerateAuthorizationCode() : string`

The existing `SignIn.cs` keeps compiling unchanged (`string` assigns to `string?`).

- [ ] **Step 1: Write the failing tests**

Append to `tests/iM.SSO.Api.Tests/EndUserTablesTests.cs`, inside the class, after `End_user_password_hasher_is_registered`:

```csharp
    [Fact]
    public void Authorization_code_table_has_unique_hash_and_restricted_end_user_fk()
    {
        _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = db.Model.FindEntityType(typeof(EndUserAuthorizationCode));
        Assert.NotNull(entity);
        Assert.Equal("end_user_authorization_codes", entity.GetTableName());

        var hash = Assert.Single(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["CodeHash"]));
        Assert.True(hash.IsUnique);
        Assert.Contains(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["EndUserId"]));

        Assert.Equal(128, entity.FindProperty(nameof(EndUserAuthorizationCode.CodeHash))!.GetMaxLength());
        Assert.Equal(128, entity.FindProperty(nameof(EndUserAuthorizationCode.ClientId))!.GetMaxLength());
        Assert.Equal(2048, entity.FindProperty(nameof(EndUserAuthorizationCode.RedirectUri))!.GetMaxLength());
        Assert.False(entity.FindProperty(nameof(EndUserAuthorizationCode.ClientId))!.IsNullable);
        Assert.False(entity.FindProperty(nameof(EndUserAuthorizationCode.RedirectUri))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(EndUserAuthorizationCode.ConsumedAt))!.IsNullable);
        Assert.Null(entity.FindProperty("IsDeleted"));

        var fk = Assert.Single(entity.GetForeignKeys());
        Assert.Equal(typeof(EndUser), fk.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);
        Assert.True(fk.IsRequired);
    }

    [Fact]
    public async Task Sign_in_log_client_id_is_optional()
    {
        _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var clientId = db.Model.FindEntityType(typeof(EndUserSignInLog))!
            .FindProperty(nameof(EndUserSignInLog.ClientId))!;
        Assert.True(clientId.IsNullable);
        Assert.Equal(128, clientId.GetMaxLength());

        var now = DateTimeOffset.UtcNow;
        var endUser = new EndUser
        {
            Id = Guid.NewGuid(),
            UserName = "noclient",
            NormalizedUserName = "NOCLIENT",
            Email = "noclient@example.com",
            NormalizedEmail = "NOCLIENT@EXAMPLE.COM",
            PasswordHash = "hash",
            DisplayName = "No Client",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.EndUsers.Add(endUser);
        var id = Guid.NewGuid();
        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = id,
            OccurredAt = now,
            EndUserId = endUser.Id,
            ClientId = null,
            IpAddress = "203.0.113.30",
            Succeeded = true,
        });
        await db.SaveChangesAsync();

        var log = await db.EndUserSignInLogs.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Null(log.ClientId);
    }
```

Create `tests/iM.SSO.Api.Tests/TokenHasherTests.cs`:

```csharp
using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Tests;

public sealed class TokenHasherTests
{
    [Fact]
    public void Authorization_code_is_43_char_base64url_and_unique()
    {
        var codes = Enumerable.Range(0, 50).Select(_ => TokenHasher.GenerateAuthorizationCode()).ToList();

        Assert.All(codes, code =>
        {
            Assert.Equal(43, code.Length);
            Assert.Matches("^[A-Za-z0-9_-]+$", code);
            Assert.Equal(64, TokenHasher.Hash(code).Length);
        });
        Assert.Equal(codes.Count, codes.Distinct(StringComparer.Ordinal).Count());
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/iM.SSO.Api.Tests --filter "FullyQualifiedName~EndUserTablesTests|FullyQualifiedName~TokenHasherTests"`
Expected: build FAILS — `EndUserAuthorizationCode`, `GenerateAuthorizationCode` do not exist; `ClientId = null` warns/fails on non-nullable.

- [ ] **Step 3: Implement the schema**

Create `src/iM.SSO.Infrastructure/Persistence/Entities/EndUserAuthorizationCode.cs`:

```csharp
namespace iM.SSO.Infrastructure.Persistence.Entities;

public class EndUserAuthorizationCode
{
    public Guid Id { get; set; }
    public required string CodeHash { get; set; }
    public Guid EndUserId { get; set; }
    public required string ClientId { get; set; }
    public required string RedirectUri { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}
```

Create `src/iM.SSO.Infrastructure/Persistence/Configurations/EndUserAuthorizationCodeConfiguration.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iM.SSO.Infrastructure.Persistence.Configurations;

public sealed class EndUserAuthorizationCodeConfiguration : IEntityTypeConfiguration<EndUserAuthorizationCode>
{
    public void Configure(EntityTypeBuilder<EndUserAuthorizationCode> builder)
    {
        builder.ToTable("end_user_authorization_codes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CodeHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.CodeHash).IsUnique();
        builder.Property(x => x.EndUserId).IsRequired();
        builder.Property(x => x.ClientId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.RedirectUri).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ExpiresAt).IsRequired();

        builder.HasIndex(x => x.EndUserId);

        builder.HasOne<EndUser>()
            .WithMany()
            .HasForeignKey(x => x.EndUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();
    }
}
```

In `src/iM.SSO.Infrastructure/Persistence/Entities/EndUserSignInLog.cs`, replace:

```csharp
    public string ClientId { get; set; } = string.Empty;
```

with:

```csharp
    public string? ClientId { get; set; }
```

In `src/iM.SSO.Infrastructure/Persistence/Configurations/EndUserSignInLogConfiguration.cs`, replace:

```csharp
        builder.Property(x => x.ClientId).HasMaxLength(128).IsRequired();
```

with:

```csharp
        builder.Property(x => x.ClientId).HasMaxLength(128);
```

In `src/iM.SSO.Infrastructure/Persistence/AppDbContext.cs`, after the `EndUserSignInLogs` line add:

```csharp
    public DbSet<EndUserAuthorizationCode> EndUserAuthorizationCodes => Set<EndUserAuthorizationCode>();
```

Replace `src/iM.SSO.Infrastructure/Security/TokenHasher.cs` with:

```csharp
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace iM.SSO.Infrastructure.Security;

public static class TokenHasher
{
    public static string Hash(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string GenerateRefreshToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    public static string GenerateAuthorizationCode() =>
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
}
```

- [ ] **Step 4: Generate the migration**

From the repo root (Postgres need not be running):

```bash
dotnet ef migrations add AddEndUserAuthorizationCodes \
  --project src/iM.SSO.Infrastructure \
  --startup-project src/iM.SSO.Infrastructure \
  --output-dir Persistence/Migrations
```

If `dotnet ef` is missing: `dotnet tool install --global dotnet-ef`.

Open the generated `<ts>_AddEndUserAuthorizationCodes.cs`. `Up` must contain only:
- `AlterColumn<string>` on `end_user_sign_in_logs.ClientId` to `nullable: true` (still `character varying(128)`)
- `CreateTable` `end_user_authorization_codes` with the FK to `end_users` (`ReferentialAction.Restrict`) and indexes on `CodeHash` (unique) and `EndUserId`

`Down` reverses both. If anything else appears (unrelated model drift), stop and report it instead of editing it away.

- [ ] **Step 5: Add the migration to the smoke test**

In `tests/iM.SSO.Api.Tests/MigratorSmokeTests.cs`, append the generated id (file name without `.cs`, e.g. `"20261218xxxxxx_AddEndUserAuthorizationCodes"`) after `"20261216135950_AddEndUsers",`.

- [ ] **Step 6: Run tests to verify they pass**

Run: `dotnet test tests/iM.SSO.Api.Tests --filter "FullyQualifiedName~EndUserTablesTests|FullyQualifiedName~TokenHasherTests|FullyQualifiedName~MigratorSmokeTests|FullyQualifiedName~EndUserSignInTests"`
Expected: PASS (existing sign-in tests unchanged and still green).

Then full suite: `dotnet test tests/iM.SSO.Api.Tests` → 93 passed (90 + 3). Restore `src/iM.SSO.Web/openapi/openapi.json` with `git restore` afterwards (the suite rewrites it; this task does not change the API).

- [ ] **Step 7: Update the graph**

Run: `graphify update .`

---

### Task 2: Sign-in slice — optional client, redirect check, authorization code

**Files:**
- Modify (replace): `src/iM.SSO.Api/Features/EndUsers/SignIn.cs`
- Modify (replace): `tests/iM.SSO.Api.Tests/EndUserSignInTests.cs`

**Interfaces:**
- Consumes: Task 1 entity, DbSet, `TokenHasher.GenerateAuthorizationCode`, `TokenHasher.Hash`; `ApplicationClient.RedirectUris`
- Produces: `EndUserSignInRequest(string? Login, string? Password, string? ClientId, string? RedirectUri, string? State)`; `EndUserSignInResponse(Guid Id, string UserName, string Email, string DisplayName, string? RedirectUrl = null)` (`RedirectUrl` omitted from JSON when null); handler signature unchanged

- [ ] **Step 1: Write the failing tests**

Replace `tests/iM.SSO.Api.Tests/EndUserSignInTests.cs` with:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

public sealed class EndUserSignInTests : IClassFixture<AuthWebApplicationFactory>
{
    private const string SignInUrl = "/api/end-users/sign-in";
    private const string Callback = "https://app.example.com/callback";
    private readonly AuthWebApplicationFactory _factory;

    public EndUserSignInTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Sign_in_without_client_returns_four_fields_and_logs_null_client()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-user-{tag}", $"si-user-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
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
        Assert.Null(log.ClientId);
        Assert.False(string.IsNullOrWhiteSpace(log.IpAddress));
        Assert.True(log.OccurredAt > DateTimeOffset.UtcNow.AddMinutes(-1));
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Sign_in_by_email_without_client_returns_200()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-mail-{tag}", $"si-mail-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"SI-MAIL-{tag.ToUpperInvariant()}@EXAMPLE.COM",
            password = "password1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(id, Guid.Parse(doc.RootElement.GetProperty("id").GetString()!));
        Assert.Single(await LogsForAsync(id));
    }

    [Fact]
    public async Task Sign_in_trims_password_like_registration()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-trim-{tag}", $"si-trim-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-trim-{tag}",
            password = "  password1  ",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_without_client_logs_bad_password_with_null_client()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-bad-{tag}", $"si-bad-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-bad-{tag}",
            password = "wrong-password",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("bad_password", log.FailureReason);
        Assert.Null(log.ClientId);
    }

    [Fact]
    public async Task Sign_in_with_client_returns_redirect_url_and_stores_hashed_code()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-code-{tag}", $"si-code-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-code-{tag}",
            password = "password1",
            clientId = $"  {clientId}  ",
            redirectUri = $"  {Callback}  ",
            state = "xyz 123",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Equal(5, root.EnumerateObject().Count());
        Assert.Equal(id, Guid.Parse(root.GetProperty("id").GetString()!));

        var redirectUrl = root.GetProperty("redirectUrl").GetString()!;
        Assert.StartsWith(Callback + "?", redirectUrl);
        var query = QueryHelpers.ParseQuery(new Uri(redirectUrl).Query);
        Assert.Equal(new[] { "code", "state" }, query.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal("xyz 123", query["state"].ToString());
        var code = query["code"].ToString();
        Assert.Equal(43, code.Length);

        var row = Assert.Single(await CodesForAsync(id));
        Assert.Equal(TokenHasher.Hash(code), row.CodeHash);
        Assert.Equal(clientId, row.ClientId);
        Assert.Equal(Callback, row.RedirectUri);
        Assert.Null(row.ConsumedAt);
        Assert.Equal(TimeSpan.FromMinutes(5), row.ExpiresAt - row.CreatedAt);
        Assert.True(row.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-1));

        var log = Assert.Single(await LogsForAsync(id));
        Assert.True(log.Succeeded);
        Assert.Equal(clientId, log.ClientId);
    }

    [Fact]
    public async Task Sign_in_with_client_without_state_omits_state()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-nost-{tag}", $"si-nost-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-nost-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var query = QueryHelpers.ParseQuery(new Uri(await RedirectUrlAsync(response)).Query);
        Assert.Equal(new[] { "code" }, query.Keys);
    }

    [Fact]
    public async Task Registered_redirect_uri_query_is_kept()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-qry-{tag}", $"si-qry-{tag}@example.com");
        const string withQuery = "https://app.example.com/cb?tenant=a";
        var clientId = await SeedClientAsync(redirectUris: [Callback, withQuery]);

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-qry-{tag}",
            password = "password1",
            clientId,
            redirectUri = withQuery,
            state = "s1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var redirectUrl = await RedirectUrlAsync(response);
        Assert.StartsWith(withQuery + "&code=", redirectUrl);
        var query = QueryHelpers.ParseQuery(new Uri(redirectUrl).Query);
        Assert.Equal("a", query["tenant"].ToString());
        Assert.Equal("s1", query["state"].ToString());
    }

    [Fact]
    public async Task Mismatched_redirect_uri_returns_401_logs_invalid_redirect_uri_and_issues_no_code()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-ruri-{tag}", $"si-ruri-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-ruri-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback + "/evil",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("invalid_redirect_uri", log.FailureReason);
        Assert.Equal(clientId, log.ClientId);
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Wrong_password_with_client_logs_bad_password_and_issues_no_code()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-cbad-{tag}", $"si-cbad-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-cbad-{tag}",
            password = "wrong-password",
            clientId,
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.Equal("bad_password", log.FailureReason);
        Assert.Equal(clientId, log.ClientId);
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Inactive_end_user_returns_401_logs_inactive_and_issues_no_code()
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
            login = $"si-off-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("inactive", log.FailureReason);
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Unknown_client_returns_401_and_logs_unknown_client()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-nocl-{tag}", $"si-nocl-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-nocl-{tag}",
            password = "password1",
            clientId = $"no-such-client-{tag}",
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("unknown_client", log.FailureReason);
        Assert.Equal($"no-such-client-{tag}", log.ClientId);
        Assert.Empty(await CodesForAsync(id));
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
            login = $"si-dis-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.Equal("unknown_client", log.FailureReason);
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Unknown_login_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var clientId = await SeedClientAsync();
        var before = await TotalsAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"nobody-{Tag()}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Equal(before, await TotalsAsync());
    }

    [Fact]
    public async Task Soft_deleted_end_user_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-gone-{tag}", $"si-gone-{tag}@example.com");

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.SingleAsync(u => u.Id == id);
            row.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-gone-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Empty(await LogsForAsync(id));
    }

    public static TheoryData<string?, string?, string?, string?, string?> InvalidPayloads => new()
    {
        { "", "password1", null, null, null },
        { "   ", "password1", null, null, null },
        { "someone", "", null, null, null },
        { "someone", "   ", null, null, null },
        { "someone", "password1", "client", null, null },
        { "someone", "password1", null, Callback, null },
        { "someone", "password1", null, null, "state" },
        { "someone", "password1", new string('c', 129), Callback, null },
        { "someone", "password1", "client", "https://app.example.com/" + new string('p', 2049 - 24), null },
        { "someone", "password1", "client", Callback, new string('s', 513) },
    };

    [Theory]
    [MemberData(nameof(InvalidPayloads))]
    public async Task Invalid_payload_returns_400_and_writes_nothing(
        string? login, string? password, string? clientId, string? redirectUri, string? state)
    {
        var client = _factory.CreateClient();
        var before = await TotalsAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new { login, password, clientId, redirectUri, state });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Single(doc.RootElement.EnumerateObject());
        Assert.Equal("Invalid sign-in payload.", doc.RootElement.GetProperty("error").GetString());
        Assert.Equal(before, await TotalsAsync());
    }

    [Fact]
    public async Task End_user_sign_in_does_not_break_operator_sign_in()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-op-{tag}", $"si-op-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var endUser = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-op-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });
        Assert.Equal(HttpStatusCode.OK, endUser.StatusCode);

        var operatorSignIn = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        Assert.Equal(HttpStatusCode.OK, operatorSignIn.StatusCode);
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

    private async Task<string> SeedClientAsync(bool isEnabled = true, List<string>? redirectUris = null)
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
            RedirectUris = redirectUris ?? [Callback],
            IsEnabled = isEnabled,
        });
        await db.SaveChangesAsync();
        return clientId;
    }

    private static async Task<string> RedirectUrlAsync(HttpResponseMessage response)
    {
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return doc.RootElement.GetProperty("redirectUrl").GetString()!;
    }

    private async Task<List<EndUserSignInLog>> LogsForAsync(Guid endUserId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserSignInLogs.AsNoTracking()
            .Where(x => x.EndUserId == endUserId)
            .ToListAsync();
    }

    private async Task<List<EndUserAuthorizationCode>> CodesForAsync(Guid endUserId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserAuthorizationCodes.AsNoTracking()
            .Where(x => x.EndUserId == endUserId)
            .ToListAsync();
    }

    private async Task<(int Logs, int Codes)> TotalsAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.EndUserSignInLogs.CountAsync(), await db.EndUserAuthorizationCodes.CountAsync());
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

The `redirectUri` length case builds exactly 2049 characters: `"https://app.example.com/"` is 24 characters plus 2025 `p`s.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/iM.SSO.Api.Tests --filter FullyQualifiedName~EndUserSignInTests`
Expected: FAIL — no-client requests return `400` (clientId still required), no `redirectUrl`, no codes.

- [ ] **Step 3: Implement the slice**

Replace `src/iM.SSO.Api/Features/EndUsers/SignIn.cs` with:

```csharp
using System.Net;
using System.Text.Json.Serialization;
using FluentValidation;
using iM.SSO.Api.Infrastructure;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserSignInRequest(
    string? Login,
    string? Password,
    string? ClientId,
    string? RedirectUri,
    string? State);

public sealed class EndUserSignInValidator : AbstractValidator<EndUserSignInRequest>
{
    private const string InvalidPayload = "Invalid sign-in payload.";

    public EndUserSignInValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            var login = request.Login?.Trim() ?? string.Empty;
            var password = request.Password?.Trim() ?? string.Empty;
            var clientId = request.ClientId?.Trim() ?? string.Empty;
            var redirectUri = request.RedirectUri?.Trim() ?? string.Empty;
            var state = request.State ?? string.Empty;
            var hasClient = clientId.Length > 0;

            if (login.Length == 0
                || password.Length == 0
                || clientId.Length > 128
                || redirectUri.Length > 2048
                || state.Length > 512
                || hasClient != (redirectUri.Length > 0)
                || (state.Length > 0 && !hasClient))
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
    string DisplayName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RedirectUrl = null);

public sealed class EndUserSignInHandler(
    AppDbContext db,
    IPasswordHasher<EndUser> hasher)
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    public async Task<EndUserSignInResponse?> HandleAsync(
        EndUserSignInRequest request,
        IPAddress? remoteIp,
        CancellationToken cancellationToken)
    {
        var normalizedLogin = (request.Login?.Trim() ?? string.Empty).ToUpperInvariant();
        var password = request.Password?.Trim() ?? string.Empty;
        var clientId = request.ClientId?.Trim() ?? string.Empty;
        var redirectUri = request.RedirectUri?.Trim() ?? string.Empty;
        var hasClient = clientId.Length > 0;

        var user = await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedUserName == normalizedLogin, cancellationToken)
                   ?? await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedLogin, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var failureReason = await GetFailureReasonAsync(user, clientId, redirectUri, password, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = Guid.NewGuid(),
            OccurredAt = now,
            EndUserId = user.Id,
            ClientId = hasClient ? clientId : null,
            IpAddress = FormatIp(remoteIp),
            Succeeded = failureReason is null,
            FailureReason = failureReason,
        });

        string? redirectUrl = null;
        if (failureReason is null && hasClient)
        {
            var code = TokenHasher.GenerateAuthorizationCode();
            db.EndUserAuthorizationCodes.Add(new EndUserAuthorizationCode
            {
                Id = Guid.NewGuid(),
                CodeHash = TokenHasher.Hash(code),
                EndUserId = user.Id,
                ClientId = clientId,
                RedirectUri = redirectUri,
                CreatedAt = now,
                ExpiresAt = now + CodeLifetime,
            });
            redirectUrl = BuildRedirectUrl(redirectUri, code, request.State);
        }

        await db.SaveChangesAsync(cancellationToken);

        return failureReason is null
            ? new EndUserSignInResponse(user.Id, user.UserName, user.Email, user.DisplayName, redirectUrl)
            : null;
    }

    private async Task<string?> GetFailureReasonAsync(
        EndUser user,
        string clientId,
        string redirectUri,
        string password,
        CancellationToken cancellationToken)
    {
        if (clientId.Length > 0)
        {
            var client = await db.ApplicationClients.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ClientId == clientId && c.IsEnabled, cancellationToken);
            if (client is null)
            {
                return "unknown_client";
            }

            if (!client.RedirectUris.Contains(redirectUri, StringComparer.Ordinal))
            {
                return "invalid_redirect_uri";
            }
        }

        if (!user.IsActive)
        {
            return "inactive";
        }

        return hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed
            ? "bad_password"
            : null;
    }

    private static string BuildRedirectUrl(string redirectUri, string code, string? state)
    {
        var query = new Dictionary<string, string?> { ["code"] = code };
        if (!string.IsNullOrEmpty(state))
        {
            query["state"] = state;
        }

        return QueryHelpers.AddQueryString(redirectUri, query);
    }

    private static string FormatIp(IPAddress? ip)
    {
        if (ip is null)
        {
            return "unknown";
        }

        var address = ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;

        // A link-local IPv6 scope suffix ("%12") can overflow the 45-char column.
        return new IPAddress(address.GetAddressBytes()).ToString();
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
                "Checks an end-user's username or email and password. Anonymous. " +
                "Without clientId, returns id, username, email, and display name. " +
                "With clientId and a registered redirectUri, also returns redirectUrl carrying a single-use " +
                "5-minute authorization code and the optional state. Does not issue tokens. " +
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

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/iM.SSO.Api.Tests --filter FullyQualifiedName~EndUserSignInTests`
Expected: 25 passed (15 facts + 10 theory cases).

Full suite: `dotnet test tests/iM.SSO.Api.Tests` → 101 passed (93 − 17 old sign-in tests + 25). Then `git restore src/iM.SSO.Web/openapi/openapi.json` (Task 3 regenerates it on purpose).

- [ ] **Step 5: Update the graph**

Run: `graphify update .`

---

### Task 3: README, generated client, full suite

**Files:**
- Modify: `README.md`
- Regenerate: `src/iM.SSO.Web/openapi/openapi.json`, `src/iM.SSO.Web/src/app/api/generated/**`

- [ ] **Step 1: Update the README**

In `README.md` under `### End-users`, replace the two bullets that start with `` `POST /api/end-users/sign-in` `` and `Authorize (` with:

```markdown
- `POST /api/end-users/sign-in` `{ login, password, clientId?, redirectUri?, state? }` → `{ id, userName, email, displayName }`. `login` is username or email. Without `clientId` it is a plain SSO sign-in. With `clientId`, `redirectUri` must exactly match one of the client's registered redirect URIs; success also returns `redirectUrl` = that URI with `code` (single-use, 5 minutes, stored only as a hash in `end_user_authorization_codes`) and `state` if sent. Invalid payload returns `400` `{ "error": "Invalid sign-in payload." }`. Every credential, client, or redirect failure returns `401` `{ "error": "Invalid credentials." }`. Each attempt by an existing end-user writes `end_user_sign_in_logs` (`unknown_client`, `invalid_redirect_uri`, `inactive`, `bad_password`, or success; `ClientId` null without a client). No rate limiting or lockout yet.
- Code exchange for tokens, `token_id` / `method`, and PKCE are not implemented yet. Operators stay on `/api/auth/*`. Auth UI remains mock.
```

- [ ] **Step 2: Regenerate the OpenAPI document and Angular client**

```bash
cd src/iM.SSO.Web && npm run api:generate
```

(If `npm` is not on PATH, use the nvm Node: `export PATH="$HOME/.nvm/versions/node/$(ls $HOME/.nvm/versions/node | tail -1)/bin:$PATH"`.)

Expected changes only: `openapi.json` sign-in request gains `redirectUri` and `state`, response gains `redirectUrl`; generated `endUserSignInRequest.ts` / `endUserSignInResponse.ts` change accordingly. Report any other churn.

- [ ] **Step 3: Run the full suite**

Run: `dotnet test tests/iM.SSO.Api.Tests`
Expected: 101 passed, 0 warnings. Afterwards `openapi.json` must equal what `api:generate` produced (`git diff --stat` shows no extra change after the run).

- [ ] **Step 4: Update the graph**

Run: `graphify update .`
