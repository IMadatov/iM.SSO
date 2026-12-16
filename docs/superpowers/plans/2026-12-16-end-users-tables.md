# End-user Tables Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add empty `end_users` and `end_user_sign_in_logs` tables so later end-user registration and sign-in have storage. No seed, no new HTTP endpoints.

**Architecture:** `EndUser : EntityBase` mirrors operator identity columns without `LastLoginAt`, roles, or permissions. `EndUserSignInLog` is append-only (not `EntityBase`) with a nullable FK to `end_users` (`ON DELETE SET NULL`). `OperatorDbInitializer` still migrates / `EnsureCreated` and seeds operators only. Both new tables stay empty.

**Tech Stack:** .NET 10, EF Core / Npgsql, `Microsoft.Extensions.Identity.Core` `PasswordHasher<EndUser>`, xUnit + `AuthWebApplicationFactory` (in-memory)

**Spec:** `docs/superpowers/specs/2026-12-16-end-users-tables-design.md`

## Global Constraints

- End-users live in `end_users`, never in operator `users`
- `EndUser` columns: `Id`, `UserName`, `NormalizedUserName`, `Email`, `NormalizedEmail`, `PasswordHash`, `DisplayName`, `IsActive`, plus `EntityBase` audit/soft-delete. No `LastLoginAt`
- Unique indexes on `NormalizedUserName` and `NormalizedEmail` across **all** rows including soft-deleted (no index filter)
- Max lengths: username 128, email 256, password hash 512, display name 256, audit strings 256
- Normalization for later writers: trim, then `ToUpperInvariant()` on the unique columns (no writer in this slice)
- `EndUserSignInLog` does **not** inherit `EntityBase`. No typed username on the log
- Log columns: `Id`, `OccurredAt`, `EndUserId` (nullable FK → `end_users.Id`, `ON DELETE SET NULL`), `ClientId` (required, max 128, **not** a FK), `IpAddress` (required, max 45), `Succeeded`, `FailureReason` (nullable, max 64)
- Indexes on log `EndUserId` and `OccurredAt`
- Do **not** seed any end-user or log row
- Do **not** add registration, sign-in, authorize, token, admin CRUD, Auth UI, or sample app
- Do **not** change operator `/api/auth/*` or `users.LastLoginAt`
- Register `IPasswordHasher<EndUser>` as singleton `PasswordHasher<EndUser>`
- Commit only if the user asks; run `graphify update .` after code changes

## Review Focus

- After host start, `end_users` and `end_user_sign_in_logs` are empty — Task 3
- Unique indexes on end-user normalized username and email have no soft-delete filter — Task 1
- Log row saves with `EndUserId` set and with `EndUserId` null — Task 2
- Operator sign-in tests still pass — Task 3
- No new public endpoints — Task 3

## File structure

| Path | Role |
|------|------|
| `src/iM.SSO.Api/Common/Persistence/Entities/EndUser.cs` | End-user identity entity |
| `src/iM.SSO.Api/Common/Persistence/Configurations/EndUserConfiguration.cs` | Table, lengths, unique indexes |
| `src/iM.SSO.Api/Common/Persistence/Entities/EndUserSignInLog.cs` | Append-only sign-in attempt row |
| `src/iM.SSO.Api/Common/Persistence/Configurations/EndUserSignInLogConfiguration.cs` | Table, FK, indexes, lengths |
| `src/iM.SSO.Api/Common/Persistence/AppDbContext.cs` | `EndUsers` and `EndUserSignInLogs` sets |
| `src/iM.SSO.Api/Program.cs` | `IPasswordHasher<EndUser>` registration |
| `src/iM.SSO.Api/Common/Persistence/Migrations/*_AddEndUsers.cs` | Creates both tables |
| `src/iM.SSO.Api/Common/Persistence/Migrations/AppDbContextModelSnapshot.cs` | Updated by `dotnet ef` |
| `tests/iM.SSO.Api.Tests/EndUserTablesTests.cs` | Empty tables, unique indexes, log FK persist |
| `README.md` | Status note: tables exist; end-user sign-in not implemented |

`OperatorDbInitializer` is **not** modified except that migrate/`EnsureCreated` will pick up the new model automatically.

---

### Task 1: EndUser entity, configuration, unique-index tests

**Files:**
- Create: `src/iM.SSO.Api/Common/Persistence/Entities/EndUser.cs`
- Create: `src/iM.SSO.Api/Common/Persistence/Configurations/EndUserConfiguration.cs`
- Modify: `src/iM.SSO.Api/Common/Persistence/AppDbContext.cs`
- Create: `tests/iM.SSO.Api.Tests/EndUserTablesTests.cs`
- Reference: `src/iM.SSO.Api/Common/Persistence/Entities/User.cs`
- Reference: `src/iM.SSO.Api/Common/Persistence/Configurations/UserConfiguration.cs`

**Interfaces:**
- Consumes: `EntityBase`, `AppDbContext`, `AuthWebApplicationFactory`
- Produces: `EndUser` with properties listed in Global Constraints; `AppDbContext.EndUsers`; unique indexes `NormalizedUserName` and `NormalizedEmail`

- [ ] **Step 1: Write the failing test**

Create `tests/iM.SSO.Api.Tests/EndUserTablesTests.cs`:

```csharp
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

public sealed class EndUserTablesTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;

    public EndUserTablesTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public void EndUser_unique_indexes_cover_normalized_username_and_email_without_filter()
    {
        _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = db.Model.FindEntityType(typeof(EndUser));
        Assert.NotNull(entity);
        Assert.Equal("end_users", entity.GetTableName());

        var userName = Assert.Single(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["NormalizedUserName"]));
        Assert.True(userName.IsUnique);
        Assert.True(string.IsNullOrEmpty(userName.GetFilter()));

        var email = Assert.Single(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["NormalizedEmail"]));
        Assert.True(email.IsUnique);
        Assert.True(string.IsNullOrEmpty(email.GetFilter()));

        Assert.Null(entity.FindProperty("LastLoginAt"));
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserTablesTests.EndUser_unique_indexes --nologo`

Expected: FAIL, `EndUser` not found (compile error).

- [ ] **Step 3: Write minimal implementation**

Create `src/iM.SSO.Api/Common/Persistence/Entities/EndUser.cs`:

```csharp
namespace iM.SSO.Api.Common.Persistence.Entities;

public class EndUser : EntityBase
{
    public string UserName { get; set; } = string.Empty;
    public string NormalizedUserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
```

Create `src/iM.SSO.Api/Common/Persistence/Configurations/EndUserConfiguration.cs`:

```csharp
using iM.SSO.Api.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iM.SSO.Api.Common.Persistence.Configurations;

public sealed class EndUserConfiguration : IEntityTypeConfiguration<EndUser>
{
    public void Configure(EntityTypeBuilder<EndUser> builder)
    {
        builder.ToTable("end_users");

        builder.Property(x => x.UserName).HasMaxLength(128).IsRequired();
        builder.Property(x => x.NormalizedUserName).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.NormalizedUserName).IsUnique();

        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        builder.HasIndex(x => x.NormalizedEmail).IsUnique();

        builder.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        builder.Property(x => x.DisplayName).HasMaxLength(256).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
    }
}
```

In `src/iM.SSO.Api/Common/Persistence/AppDbContext.cs`, add after `ApplicationClients`:

```csharp
    public DbSet<EndUser> EndUsers => Set<EndUser>();
```

Configurations are applied from the assembly; no extra `OnModelCreating` registration.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserTablesTests.EndUser_unique_indexes --nologo`

Expected: PASS

- [ ] **Step 5: Commit** (only if the user asks)

```bash
git add src/iM.SSO.Api/Common/Persistence/Entities/EndUser.cs \
  src/iM.SSO.Api/Common/Persistence/Configurations/EndUserConfiguration.cs \
  src/iM.SSO.Api/Common/Persistence/AppDbContext.cs \
  tests/iM.SSO.Api.Tests/EndUserTablesTests.cs
git commit -m "$(cat <<'EOF'
Add end_users identity table separate from operators.

EOF
)"
```

---

### Task 2: EndUserSignInLog entity, nullable FK, persist tests

**Files:**
- Create: `src/iM.SSO.Api/Common/Persistence/Entities/EndUserSignInLog.cs`
- Create: `src/iM.SSO.Api/Common/Persistence/Configurations/EndUserSignInLogConfiguration.cs`
- Modify: `src/iM.SSO.Api/Common/Persistence/AppDbContext.cs`
- Modify: `tests/iM.SSO.Api.Tests/EndUserTablesTests.cs`

**Interfaces:**
- Consumes: `EndUser`, `AppDbContext.EndUsers` from Task 1
- Produces: `EndUserSignInLog`; `AppDbContext.EndUserSignInLogs`; FK `EndUserId` → `EndUser.Id` with `DeleteBehavior.SetNull`

- [ ] **Step 1: Write the failing tests**

Append these tests to `EndUserTablesTests` (keep the Task 1 test):

```csharp
    [Fact]
    public async Task Sign_in_log_persists_with_end_user_fk()
    {
        _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTimeOffset.UtcNow;
        var endUser = new EndUser
        {
            Id = Guid.NewGuid(),
            UserName = "pat",
            NormalizedUserName = "PAT",
            Email = "pat@example.com",
            NormalizedEmail = "PAT@EXAMPLE.COM",
            PasswordHash = "hash",
            DisplayName = "Pat",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.EndUsers.Add(endUser);
        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = Guid.NewGuid(),
            OccurredAt = now,
            EndUserId = endUser.Id,
            ClientId = "imssocid-hr-portal-example",
            IpAddress = "203.0.113.10",
            Succeeded = true,
            FailureReason = null,
        });
        await db.SaveChangesAsync();

        var log = Assert.Single(db.EndUserSignInLogs.Where(x => x.EndUserId == endUser.Id));
        Assert.True(log.Succeeded);
        Assert.Equal("imssocid-hr-portal-example", log.ClientId);
        Assert.Equal("203.0.113.10", log.IpAddress);
        Assert.Null(log.FailureReason);
    }

    [Fact]
    public async Task Sign_in_log_persists_when_end_user_is_missing()
    {
        _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var id = Guid.NewGuid();
        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = id,
            OccurredAt = DateTimeOffset.UtcNow,
            EndUserId = null,
            ClientId = "unknown-client",
            IpAddress = "198.51.100.20",
            Succeeded = false,
            FailureReason = "unknown_user",
        });
        await db.SaveChangesAsync();

        var log = await db.EndUserSignInLogs.SingleAsync(x => x.Id == id);
        Assert.Null(log.EndUserId);
        Assert.False(log.Succeeded);
        Assert.Equal("unknown_user", log.FailureReason);
        Assert.Equal("unknown-client", log.ClientId);
    }

    [Fact]
    public void Sign_in_log_fk_sets_null_on_end_user_delete()
    {
        _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = db.Model.FindEntityType(typeof(EndUserSignInLog));
        Assert.NotNull(entity);
        Assert.Equal("end_user_sign_in_logs", entity.GetTableName());
        Assert.Null(entity.FindProperty("UserName"));

        var fk = Assert.Single(entity.GetForeignKeys());
        Assert.Equal(typeof(EndUser), fk.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.SetNull, fk.DeleteBehavior);
        Assert.False(fk.IsRequired);

        Assert.Contains(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["EndUserId"]));
        Assert.Contains(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(["OccurredAt"]));
    }
```

Add `using Microsoft.EntityFrameworkCore;` is already present from Task 1.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserTablesTests.Sign_in_log --nologo`

Expected: FAIL, `EndUserSignInLog` not found (compile error).

- [ ] **Step 3: Write minimal implementation**

Create `src/iM.SSO.Api/Common/Persistence/Entities/EndUserSignInLog.cs`:

```csharp
namespace iM.SSO.Api.Common.Persistence.Entities;

public class EndUserSignInLog
{
    public Guid Id { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public Guid? EndUserId { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public bool Succeeded { get; set; }
    public string? FailureReason { get; set; }
}
```

Create `src/iM.SSO.Api/Common/Persistence/Configurations/EndUserSignInLogConfiguration.cs`:

```csharp
using iM.SSO.Api.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iM.SSO.Api.Common.Persistence.Configurations;

public sealed class EndUserSignInLogConfiguration : IEntityTypeConfiguration<EndUserSignInLog>
{
    public void Configure(EntityTypeBuilder<EndUserSignInLog> builder)
    {
        builder.ToTable("end_user_sign_in_logs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.ClientId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(45).IsRequired();
        builder.Property(x => x.Succeeded).IsRequired();
        builder.Property(x => x.FailureReason).HasMaxLength(64);

        builder.HasIndex(x => x.EndUserId);
        builder.HasIndex(x => x.OccurredAt);

        builder.HasOne<EndUser>()
            .WithMany()
            .HasForeignKey(x => x.EndUserId)
            .OnDelete(DeleteBehavior.SetNull)
            .IsRequired(false);
    }
}
```

In `AppDbContext.cs`, add after `EndUsers`:

```csharp
    public DbSet<EndUserSignInLog> EndUserSignInLogs => Set<EndUserSignInLog>();
```

Do **not** add `EndUserSignInLog` to the `EntityBase` soft-delete filter. `IsEntityBase` already skips types that do not inherit `EntityBase`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserTablesTests --nologo`

Expected: PASS (all `EndUserTablesTests`)

In-memory does not need to enforce the FK for these persist tests; the model test asserts `DeleteBehavior.SetNull`.

- [ ] **Step 5: Commit** (only if the user asks)

```bash
git add src/iM.SSO.Api/Common/Persistence/Entities/EndUserSignInLog.cs \
  src/iM.SSO.Api/Common/Persistence/Configurations/EndUserSignInLogConfiguration.cs \
  src/iM.SSO.Api/Common/Persistence/AppDbContext.cs \
  tests/iM.SSO.Api.Tests/EndUserTablesTests.cs
git commit -m "$(cat <<'EOF'
Add end-user sign-in log table with optional end-user FK.

EOF
)"
```

---

### Task 3: Migration, hasher, empty tables, README

**Files:**
- Modify: `src/iM.SSO.Api/Program.cs`
- Create: `src/iM.SSO.Api/Common/Persistence/Migrations/<timestamp>_AddEndUsers.cs` (generated)
- Create: `src/iM.SSO.Api/Common/Persistence/Migrations/<timestamp>_AddEndUsers.Designer.cs` (generated)
- Modify: `src/iM.SSO.Api/Common/Persistence/Migrations/AppDbContextModelSnapshot.cs` (generated)
- Modify: `tests/iM.SSO.Api.Tests/EndUserTablesTests.cs`
- Modify: `README.md`
- Reference: `src/iM.SSO.Api/Common/Persistence/OperatorDbInitializer.cs` (do not seed end-users)

**Interfaces:**
- Consumes: `EndUser`, `EndUserSignInLog`, `AppDbContext` from Tasks 1–2
- Produces: migration creating `end_users` and `end_user_sign_in_logs`; `IPasswordHasher<EndUser>` in DI; empty-table assertion after host start

- [ ] **Step 1: Write the failing tests**

Append to `EndUserTablesTests`:

```csharp
    [Fact]
    public async Task Host_start_leaves_end_user_tables_empty()
    {
        _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(0, await db.EndUsers.IgnoreQueryFilters().CountAsync());
        Assert.Equal(0, await db.EndUserSignInLogs.CountAsync());
        Assert.True(await db.Users.AnyAsync());
    }

    [Fact]
    public void End_user_password_hasher_is_registered()
    {
        _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        var hasher = scope.ServiceProvider.GetService<Microsoft.AspNetCore.Identity.IPasswordHasher<EndUser>>();
        Assert.NotNull(hasher);
    }
```

`IgnoreQueryFilters` is required so a future soft-deleted row would still count; with no seed the count is 0 either way.

- [ ] **Step 2: Run tests to verify hasher test fails**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserTablesTests.End_user_password_hasher --nologo`

Expected: FAIL, hasher is null.

The empty-tables test may already pass on in-memory `EnsureCreated` after Tasks 1–2. That is fine. Relational migrate still needs the EF migration in Step 3.

- [ ] **Step 3: Register hasher, add migration, update README**

In `src/iM.SSO.Api/Program.cs`, after the `ApplicationClient` hasher line:

```csharp
builder.Services.AddSingleton<IPasswordHasher<ApplicationClient>, PasswordHasher<ApplicationClient>>();
builder.Services.AddSingleton<IPasswordHasher<EndUser>, PasswordHasher<EndUser>>();
```

Add `using iM.SSO.Api.Common.Persistence.Entities;` if `EndUser` is not already in scope (`Program.cs` already imports that namespace).

Do **not** change `OperatorDbInitializer.InitializeAsync`. It must not insert `EndUser` or `EndUserSignInLog` rows.

From the repo root, add the migration (design-time factory uses Npgsql; Postgres does not need to be running for `migrations add`):

```bash
dotnet ef migrations add AddEndUsers --project src/iM.SSO.Api --startup-project src/iM.SSO.Api --output-dir Common/Persistence/Migrations
```

If `dotnet ef` is missing: `dotnet tool install --global dotnet-ef`.

Open the generated `*_AddEndUsers.cs` and confirm `Up` creates:

- table `end_users` with operator-like identity columns, **no** `LastLoginAt`, PK `Id`, unique indexes `IX_end_users_NormalizedUserName` and `IX_end_users_NormalizedEmail`
- table `end_user_sign_in_logs` with nullable `EndUserId`, FK to `end_users` `onDelete: ReferentialAction.SetNull`, indexes on `EndUserId` and `OccurredAt`

If the generator omits `SetNull`, fix the configuration and regenerate; do not hand-edit unrelated snapshot entities.

In `README.md` Status, after the Admin clients bullet, add:

```markdown
### End-users

- Tables `end_users` and `end_user_sign_in_logs` exist. No seed. End-user registration and sign-in are not implemented yet. Operators stay on `/api/auth/*`.
```

- [ ] **Step 4: Run tests to verify they pass**

Run:

```bash
dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~EndUserTablesTests --nologo
dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~AuthEndpointsTests --nologo
```

Expected: PASS both. Auth tests prove operator seed and sign-in still work.

- [ ] **Step 5: Update graphify and commit** (commit only if the user asks)

```bash
graphify update .
git add src/iM.SSO.Api/Program.cs \
  src/iM.SSO.Api/Common/Persistence/Migrations \
  tests/iM.SSO.Api.Tests/EndUserTablesTests.cs \
  README.md
git commit -m "$(cat <<'EOF'
Migrate empty end-user and sign-in log tables.

EOF
)"
```

---

## Self-review (plan vs spec)

| Spec item | Task |
|-----------|------|
| `EndUser` / `end_users` | 1 |
| Unique username/email including soft-deleted | 1 |
| No `LastLoginAt` | 1 |
| `EndUserSignInLog` / `end_user_sign_in_logs` | 2 |
| Nullable FK, `ON DELETE SET NULL` | 2 |
| No typed username on log | 2 |
| `ClientId` not a FK | 2 |
| No seed | 3 |
| Hasher registered | 3 |
| Empty tables after start | 3 |
| Operators unchanged | 3 |
| No new endpoints | 3 (none added) |
| README note | 3 |
