# Backend Slice Layout Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Restructure the backend to the guider layout: `Api` / `Infrastructure` / `Shared` / `Migrator`, convert Auth to full slices, leave Admin and EndUsers on `*EndpointGroup` files.

**Architecture:** Split persistence and security services out of `iM.SSO.Api`. Auth requests flow Endpoint → `ValidationEndpointFilter` → concrete Handler → Infrastructure. HTTP contracts stay unchanged. Local API startup still migrates and seeds; Migrator only migrates.

**Tech Stack:** .NET 10, Minimal APIs, EF Core, FluentValidation, Aspire AppHost, xUnit + `AuthWebApplicationFactory`

**Spec:** `docs/superpowers/specs/2026-12-17-backend-slice-layout-design.md`

## Global Constraints

- Keep routes, JSON fields, status codes, OpenAPI names, tag `OperatorAuth`, and Aspire API port `5241`
- Blank sign-in email/password stays `401`; forgot-password stays `200`; reset-password stays `501`
- Admin `400` `{ "error": "..." }`, missing `404`, end-user `409` `{ "error", "field" }` stay
- No MediatR, no `ISignInHandler`, no Worker/Hangfire/ffmpeg/MinIO/SignalR
- Do not convert Admin or EndUsers to slices in this pass
- Do not switch existing errors to ProblemDetails
- `JwtOptions` moves to Infrastructure with `OperatorTokenService` (spec listed it under Api; token issuance cannot compile otherwise). JWT bearer middleware stays in Api
- Aspire `AddNpgsqlDbContext<AppDbContext>("sso-db")` stays in Api `Program.cs`
- `TreatWarningsAsErrors` only if the solution builds with zero warnings after the move
- Commit only if the user asks
- After code changes, run `graphify update .`
- Before exploring code, run `graphify query` when `graphify-out/graph.json` exists

## Review Focus

- Existing Auth HTTP tests still pass with the same bodies — Task 7
- `AppDbContext` assembly is `iM.SSO.Infrastructure` — Task 4
- Admin clients/roles tests still pass after the split — Task 4
- Migrator builds and does not seed — Task 5
- OpenAPI still exposes `SignIn` under `OperatorAuth` — Task 7

## File structure

| Path | Role |
|------|------|
| `Directory.Build.props` | Shared TFM / nullable / implicit usings |
| `src/iM.SSO.Shared/` | Permissions, roles, error types |
| `src/iM.SSO.Infrastructure/` | EF, cache, tokens, permission resolver, seed/migrate helper |
| `src/iM.SSO.Migrator/` | CI migrate-only console host |
| `src/iM.SSO.Api/Features/Auth/**` | Auth slices |
| `src/iM.SSO.Api/Infrastructure/ValidationEndpointFilter.cs` | FluentValidation endpoint filter |
| `src/iM.SSO.Api/Auth/CurrentUserAccessor.cs` | Current operator id for Me |
| `tests/iM.SSO.Api.Tests/*` | Namespace + assembly assertion updates |
| `README.md` | New solution layout |

---

### Task 1: Baseline

**Files:**
- Test: `tests/iM.SSO.Api.Tests/AuthEndpointsTests.cs`

**Interfaces:**
- Consumes: current solution
- Produces: green baseline for later comparison

- [ ] **Step 1: Run the current test suite**

Run: `dotnet test iM.SSO.slnx --nologo`
Expected: PASS, all existing tests green

- [ ] **Step 2: Commit only if the user asked**

---

### Task 2: Shared projects and empty hosts

**Files:**
- Create: `Directory.Build.props`
- Create: `src/iM.SSO.Shared/iM.SSO.Shared.csproj`
- Create: `src/iM.SSO.Infrastructure/iM.SSO.Infrastructure.csproj`
- Create: `src/iM.SSO.Migrator/iM.SSO.Migrator.csproj`
- Create: `src/iM.SSO.Migrator/Program.cs`
- Modify: `iM.SSO.slnx`
- Modify: `src/iM.SSO.Api/iM.SSO.Api.csproj`
- Modify: `tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj`

**Interfaces:**
- Consumes: current Api package versions
- Produces: empty `iM.SSO.Shared`, `iM.SSO.Infrastructure`, `iM.SSO.Migrator` referenced by the solution

- [ ] **Step 1: Write `Directory.Build.props`**

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
```

Do not set `TreatWarningsAsErrors` yet.

- [ ] **Step 2: Create Shared csproj**

```xml
<Project Sdk="Microsoft.NET.Sdk">
</Project>
```

`Directory.Build.props` supplies TFM.

- [ ] **Step 3: Create Infrastructure csproj**

Move EF/Identity/JWT/HybridCache/Aspire data packages off a later Api edit; for now Infrastructure needs:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="Aspire.Npgsql.EntityFrameworkCore.PostgreSQL" Version="17.0.1" />
    <PackageReference Include="Aspire.StackExchange.Redis.DistributedCaching" Version="17.0.1" />
    <PackageReference Include="Microsoft.Extensions.Caching.Hybrid" Version="11.1.0" />
    <PackageReference Include="Microsoft.Extensions.Identity.Core" Version="10.0.15" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.15">
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
      <PrivateAssets>all</PrivateAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.IdentityModel.JsonWebTokens" Version="8.19.2" />
    <PackageReference Include="Microsoft.Extensions.Options.ConfigurationExtensions" Version="10.0.15" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\iM.SSO.Shared\iM.SSO.Shared.csproj" />
  </ItemGroup>
</Project>
```

If `Microsoft.Extensions.Options.ConfigurationExtensions` 10.0.15 does not restore, use the version already pulled by the Api packages.

Infrastructure also needs `FrameworkReference Include="Microsoft.AspNetCore.App"` because cache and hosting abstractions currently compile in the web SDK Api project. Add that framework reference.

- [ ] **Step 4: Create Migrator csproj and stub Program**

`src/iM.SSO.Migrator/iM.SSO.Migrator.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\iM.SSO.Infrastructure\iM.SSO.Infrastructure.csproj" />
  </ItemGroup>
</Project>
```

`src/iM.SSO.Migrator/Program.cs`:

```csharp
Console.WriteLine("iM.SSO.Migrator stub");
return 0;
```

- [ ] **Step 5: Point Api and tests at the new projects**

Add to `src/iM.SSO.Api/iM.SSO.Api.csproj`:

```xml
<ProjectReference Include="..\iM.SSO.Infrastructure\iM.SSO.Infrastructure.csproj" />
<ProjectReference Include="..\iM.SSO.Shared\iM.SSO.Shared.csproj" />
```

Keep the ServiceDefaults reference.

Add to `tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj`:

```xml
<ProjectReference Include="..\..\src\iM.SSO.Infrastructure\iM.SSO.Infrastructure.csproj" />
```

- [ ] **Step 6: Update `iM.SSO.slnx`**

```xml
<Solution>
  <Folder Name="/src/">
    <Project Path="src/iM.SSO.Api/iM.SSO.Api.csproj" />
    <Project Path="src/iM.SSO.Infrastructure/iM.SSO.Infrastructure.csproj" />
    <Project Path="src/iM.SSO.Shared/iM.SSO.Shared.csproj" />
    <Project Path="src/iM.SSO.Migrator/iM.SSO.Migrator.csproj" />
    <Project Path="src/iM.SSO.AppHost/iM.SSO.AppHost.csproj" />
    <Project Path="src/iM.SSO.ServiceDefaults/iM.SSO.ServiceDefaults.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj" />
  </Folder>
</Solution>
```

- [ ] **Step 7: Build**

Run: `dotnet build iM.SSO.slnx --nologo`
Expected: PASS

- [ ] **Step 8: Commit only if the user asked**

---

### Task 3: Shared contracts

**Files:**
- Create: `src/iM.SSO.Shared/Auth/Permissions.cs`
- Create: `src/iM.SSO.Shared/Auth/SystemRoles.cs`
- Create: `src/iM.SSO.Shared/Errors/ErrorKeys.cs`
- Create: `src/iM.SSO.Shared/Errors/AppException.cs`
- Modify: remaining Api/tests files that use `Permissions` / `SystemRoles` (usings only after Task 4 can wait; for this task add Shared files and keep old Api copies until Task 4 deletes them)

**Interfaces:**
- Consumes: current `Permissions` and `SystemRoles` members
- Produces: `iM.SSO.Shared.Auth.Permissions`, `SystemRoles`, `PermissionGroup`; `iM.SSO.Shared.Errors.AppException`; `ErrorKeys`

- [ ] **Step 1: Copy Permissions and SystemRoles into Shared**

Copy `src/iM.SSO.Api/Common/Identity/Permissions.cs` to `src/iM.SSO.Shared/Auth/Permissions.cs` and change the namespace to `iM.SSO.Shared.Auth`. Keep every constant, `Catalog`, `SeedByRole`, `IsKnown`, `NormalizeEffective`, `CatalogGroups`, and `PermissionGroup`.

Copy `SystemRoles.cs` the same way to `src/iM.SSO.Shared/Auth/SystemRoles.cs` with namespace `iM.SSO.Shared.Auth`.

- [ ] **Step 2: Add error types**

`src/iM.SSO.Shared/Errors/ErrorKeys.cs`:

```csharp
namespace iM.SSO.Shared.Errors;

public static class ErrorKeys
{
    public const string Unauthorized = "unauthorized";
    public const string NotFound = "not_found";
    public const string Validation = "validation";
    public const string Conflict = "conflict";
}
```

`src/iM.SSO.Shared/Errors/AppException.cs`:

```csharp
namespace iM.SSO.Shared.Errors;

public sealed class AppException : Exception
{
    public AppException(int statusCode, string errorKey, string message)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorKey = errorKey;
    }

    public int StatusCode { get; }
    public string ErrorKey { get; }

    public static AppException Unauthorized() =>
        new(StatusCodes.Status401Unauthorized, ErrorKeys.Unauthorized, "Unauthorized");
}
```

Shared is not a web SDK project. Do **not** use `StatusCodes`. Use integer literals:

```csharp
public static AppException Unauthorized() =>
    new(401, ErrorKeys.Unauthorized, "Unauthorized");

public static AppException NotFound(string errorKey) =>
    new(404, errorKey, "Not found");

public static AppException Conflict(string errorKey) =>
    new(409, errorKey, "Conflict");
```

Existing endpoints do not throw `AppException` in this pass.

- [ ] **Step 3: Build Shared**

Run: `dotnet build src/iM.SSO.Shared/iM.SSO.Shared.csproj --nologo`
Expected: PASS

- [ ] **Step 4: Commit only if the user asked**

---

### Task 4: Move Infrastructure and rewire the host

**Files:**
- Move every file listed below
- Create: `src/iM.SSO.Infrastructure/DependencyInjection.cs`
- Modify: `src/iM.SSO.Api/Program.cs`
- Modify: remaining Api feature files and all tests listed in the using-map
- Modify: `src/iM.SSO.Api/iM.SSO.Api.csproj` (drop packages that now live on Infrastructure, keep JwtBearer, OpenApi, Scalar, Aspire hosting packages needed by the web host)
- Modify: `tests/iM.SSO.Api.Tests/AssemblySmokeTests.cs`
- Delete: empty `src/iM.SSO.Api/Common/Behaviors/.gitkeep`
- Delete: old copies under `src/iM.SSO.Api/Common/{Persistence,Caching,Security}` and `Permissions.cs`, `SystemRoles.cs`, `JwtOptions.cs`, `IPermissionResolver.cs`, `PermissionResolver.cs`

**Move map** (`git mv` each file, then change namespaces):

Persistence → `src/iM.SSO.Infrastructure/Persistence/` keeping subfolders `Entities/`, `Configurations/`, `Interceptors/`, `Migrations/`

- `AppDbContext.cs` → namespace `iM.SSO.Infrastructure.Persistence`
- `AppDbContextFactory.cs` → same
- `OperatorDbInitializer.cs` → same
- all `Entities/*.cs` → `iM.SSO.Infrastructure.Persistence.Entities`
- all `Configurations/*.cs` → `iM.SSO.Infrastructure.Persistence.Configurations`
- all `Interceptors/*.cs` → `iM.SSO.Infrastructure.Persistence.Interceptors`
- all `Migrations/*.cs` → `iM.SSO.Infrastructure.Persistence.Migrations`

In every migration, Designer, and snapshot file, replace:

- `iM.SSO.Api.Common.Persistence.Entities` → `iM.SSO.Infrastructure.Persistence.Entities`
- `iM.SSO.Api.Common.Persistence` → `iM.SSO.Infrastructure.Persistence`

Caching:

- `ICacheManager.cs`, `CacheManager.cs` → `src/iM.SSO.Infrastructure/Caching/` namespace `iM.SSO.Infrastructure.Caching`

Security:

- `IOperatorTokenService.cs`, `OperatorTokenService.cs`, `TokenHasher.cs`, `TokenPairResult.cs`, `ClientIdGenerator.cs`, `ClientSecretGenerator.cs` → `src/iM.SSO.Infrastructure/Security/` namespace `iM.SSO.Infrastructure.Security`
- Move `JwtOptions.cs` → `src/iM.SSO.Infrastructure/Security/JwtOptions.cs` namespace `iM.SSO.Infrastructure.Security`

Identity data:

- `IPermissionResolver.cs`, `PermissionResolver.cs` → `src/iM.SSO.Infrastructure/Identity/` namespace `iM.SSO.Infrastructure.Identity`

Leave in Api:

- `AuthorizationPolicies.cs` — move to `src/iM.SSO.Api/Auth/AuthorizationPolicies.cs`, namespace `iM.SSO.Api.Auth`
- Queryable helpers stay in `src/iM.SSO.Api/Common/Queryable/`
- `IEndpointGroup` stays in `src/iM.SSO.Api/Common/Extensions/`

**Interfaces:**
- Consumes: Shared `Permissions`, `SystemRoles`
- Produces: `AppDbContext` in assembly `iM.SSO.Infrastructure`; `AddInfrastructure()` for cache/token/permission/hasher/interceptor services

- [ ] **Step 1: Move files with `git mv` and rewrite namespaces**

Use `git mv` so history follows. After the move, replace usings:

| Old | New |
|-----|-----|
| `iM.SSO.Api.Common.Persistence` | `iM.SSO.Infrastructure.Persistence` |
| `iM.SSO.Api.Common.Persistence.Entities` | `iM.SSO.Infrastructure.Persistence.Entities` |
| `iM.SSO.Api.Common.Persistence.Interceptors` | `iM.SSO.Infrastructure.Persistence.Interceptors` |
| `iM.SSO.Api.Common.Caching` | `iM.SSO.Infrastructure.Caching` |
| `iM.SSO.Api.Common.Security` | `iM.SSO.Infrastructure.Security` |
| `iM.SSO.Api.Common.Identity` for `Permissions`/`SystemRoles` | `iM.SSO.Shared.Auth` |
| `IPermissionResolver` / `PermissionResolver` | `iM.SSO.Infrastructure.Identity` |
| `JwtOptions` | `iM.SSO.Infrastructure.Security` |
| `AuthorizationPolicies` | `iM.SSO.Api.Auth` |

`OperatorTokenService` usings become:

```csharp
using iM.SSO.Infrastructure.Identity;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Shared.Auth;
```

`OperatorDbInitializer` uses `iM.SSO.Shared.Auth`.

- [ ] **Step 2: Add `AddInfrastructure`**

`src/iM.SSO.Infrastructure/DependencyInjection.cs`:

```csharp
using iM.SSO.Infrastructure.Caching;
using iM.SSO.Infrastructure.Identity;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Persistence.Interceptors;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace iM.SSO.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AuditSaveChangesInterceptor>();
        services.AddSingleton<IDbContextOptionsConfiguration<AppDbContext>, AuditInterceptorDbContextConfiguration>();
        services.AddSingleton<ICacheManager, CacheManager>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<IPasswordHasher<ApplicationClient>, PasswordHasher<ApplicationClient>>();
        services.AddSingleton<IPasswordHasher<EndUser>, PasswordHasher<EndUser>>();
        services.AddScoped<IPermissionResolver, PermissionResolver>();
        services.AddScoped<IOperatorTokenService, OperatorTokenService>();
        return services;
    }
}
```

Api `Program.cs` still registers HybridCache, Redis, JwtBearer, and `AddNpgsqlDbContext<AppDbContext>("sso-db")`. Remove the duplicate singleton/scoped registrations that `AddInfrastructure` now owns. Keep `Configure<JwtOptions>`.

Call:

```csharp
builder.Services.AddInfrastructure();
```

after HybridCache registration.

Keep:

```csharp
await OperatorDbInitializer.InitializeAsync(app.Services);
```

with the new namespace.

- [ ] **Step 3: Update remaining Api features and tests**

Update usings in:

- `Features/Admin/*.cs`
- `Features/EndUsers/*.cs`
- `Features/Auth/AuthEndpointGroup.cs` (still present until Task 7)
- every test file that imported the old namespaces
- `AuthWebApplicationFactory.cs`

`AssemblySmokeTests.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;

namespace iM.SSO.Api.Tests;

public sealed class AssemblySmokeTests
{
    [Fact]
    public void Infrastructure_assembly_loads_and_exposes_AppDbContext()
    {
        var type = typeof(AppDbContext);

        Assert.Equal("iM.SSO.Infrastructure", type.Assembly.GetName().Name);
        Assert.Equal("AppDbContext", type.Name);
    }
}
```

- [ ] **Step 4: Slim the Api csproj**

Api keeps:

- `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` **or** rely on Infrastructure + Aspire host — keep the Aspire EF package on Api if `AddNpgsqlDbContext` requires it at the host. If the host extension lives in that package, keep it on Api.
- `Aspire.StackExchange.Redis.DistributedCaching`
- `Microsoft.AspNetCore.Authentication.JwtBearer`
- `Microsoft.Extensions.Caching.Hybrid`
- `Microsoft.AspNetCore.OpenApi`
- `Scalar.AspNetCore`

Remove from Api if Infrastructure now owns them and Api still compiles:

- `Microsoft.EntityFrameworkCore.Design`
- `Microsoft.IdentityModel.JsonWebTokens`
- `Microsoft.Extensions.Identity.Core` if no remaining Api file needs it

If `AddNpgsqlDbContext` fails to compile after removing the Aspire EF package from Api, put that package back on Api.

- [ ] **Step 5: Build and test**

Run: `dotnet test iM.SSO.slnx --nologo`
Expected: PASS. If EF cannot find migrations, a namespace string in a snapshot/Designer file was missed.

- [ ] **Step 6: Run `graphify update .`**

- [ ] **Step 7: Commit only if the user asked**

---

### Task 5: Migrator

**Files:**
- Modify: `src/iM.SSO.Migrator/Program.cs`
- Create: `src/iM.SSO.Migrator/appsettings.json`
- Create: `tests/iM.SSO.Api.Tests/MigratorSmokeTests.cs`

**Interfaces:**
- Consumes: `AppDbContext`, Npgsql
- Produces: Migrator exits 0 after `Database.Migrate()`; does not call `OperatorDbInitializer`

- [ ] **Step 1: Write the failing smoke test**

`tests/iM.SSO.Api.Tests/MigratorSmokeTests.cs`:

```csharp
namespace iM.SSO.Api.Tests;

public sealed class MigratorSmokeTests
{
    [Fact]
    public void Migrator_assembly_is_named_iM_SSO_Migrator()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "iM.SSO.Migrator", "iM.SSO.Migrator.csproj"));

        Assert.True(File.Exists(path), path);
    }
}
```

Adjust the relative path if the test output depth differs; the assertion is that the Migrator project exists in the repo. Also add a project reference from the test project to Migrator **only if** needed. Prefer not referencing the exe from tests. The file-exists check is enough for wiring; `dotnet build src/iM.SSO.Migrator/iM.SSO.Migrator.csproj` is the real compile check.

- [ ] **Step 2: Run the test to see current state**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter Migrator_assembly_is_named_iM_SSO_Migrator --nologo`
Expected: PASS once Task 2 created the csproj. If it fails, fix the path.

- [ ] **Step 3: Implement Migrator Program**

`src/iM.SSO.Migrator/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "sso-db": "Host=localhost;Port=5434;Database=sso-db;Username=postgres;Password=postgres"
  }
}
```

`src/iM.SSO.Migrator/Program.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("sso-db")
    ?? builder.Configuration["ConnectionStrings:sso-db"];

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("ConnectionStrings:sso-db is required.");
    return 1;
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

using var host = builder.Build();
await using var scope = host.Services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
await db.Database.MigrateAsync();
Console.WriteLine("Migrations applied.");
return 0;
```

Add package references to Migrator as needed:

- `Microsoft.Extensions.Hosting`
- `Npgsql.EntityFrameworkCore.PostgreSQL`

Do **not** call `OperatorDbInitializer`. Do **not** seed.

Copy `appsettings.json` to output:

```xml
<ItemGroup>
  <None Update="appsettings.json">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </None>
</ItemGroup>
```

- [ ] **Step 4: Build Migrator**

Run: `dotnet build src/iM.SSO.Migrator/iM.SSO.Migrator.csproj --nologo`
Expected: PASS

Do not run Migrator against Postgres in this task unless a local Aspire DB is already up. The required check is a successful build.

- [ ] **Step 5: Commit only if the user asked**

---

### Task 6: Validation filter and CurrentUserAccessor

**Files:**
- Modify: `src/iM.SSO.Api/iM.SSO.Api.csproj` (add FluentValidation)
- Create: `src/iM.SSO.Api/Infrastructure/ValidationEndpointFilter.cs`
- Create: `src/iM.SSO.Api/Auth/CurrentUserAccessor.cs`
- Create: `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs`

**Interfaces:**
- Consumes: FluentValidation `IValidator<T>`
- Produces: `ValidationEndpointFilter<T>`; `CurrentUserAccessor.TryGetUserId(out Guid userId)`; `AddApiFeatures()`

- [ ] **Step 1: Add FluentValidation package**

Add to Api csproj:

```xml
<PackageReference Include="FluentValidation" Version="12.0.0" />
<PackageReference Include="FluentValidation.DependencyInjectionExtensions" Version="12.0.0" />
```

If restore fails, use the latest 12.x that restores.

- [ ] **Step 2: Write the filter**

```csharp
using FluentValidation;

namespace iM.SSO.Api.Infrastructure;

public sealed class ValidationEndpointFilter<T> : IEndpointFilter
    where T : class
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var validator = context.HttpContext.RequestServices.GetService<IValidator<T>>();
        if (validator is null)
        {
            return await next(context);
        }

        var argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (argument is null)
        {
            return await next(context);
        }

        var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
        if (result.IsValid)
        {
            return await next(context);
        }

        return Results.BadRequest(new { error = result.Errors[0].ErrorMessage });
    }
}
```

- [ ] **Step 3: Write CurrentUserAccessor**

```csharp
using System.Security.Claims;

namespace iM.SSO.Api.Auth;

public sealed class CurrentUserAccessor(IHttpContextAccessor httpContextAccessor)
{
    public bool TryGetUserId(out Guid userId)
    {
        userId = default;
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal is null)
        {
            return false;
        }

        var sub = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? principal.FindFirstValue("sub");
        return sub is not null && Guid.TryParse(sub, out userId);
    }
}
```

- [ ] **Step 4: Add feature DI stub**

```csharp
using FluentValidation;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Extensions;

public static class FeatureServiceExtensions
{
    public static IServiceCollection AddApiFeatures(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<CurrentUserAccessor>();
        services.AddValidatorsFromAssemblyContaining<Program>();
        return services;
    }
}
```

Call `builder.Services.AddApiFeatures();` from `Program.cs`. `Program.cs` already calls `AddHttpContextAccessor`; remove the duplicate in `Program.cs` if both would register it.

Handler registrations are added in Task 7.

- [ ] **Step 5: Build**

Run: `dotnet build src/iM.SSO.Api/iM.SSO.Api.csproj --nologo`
Expected: PASS

- [ ] **Step 6: Commit only if the user asked**

---

### Task 7: Convert Auth to full slices

**Files:**
- Create all Auth slice files listed in the spec
- Create: `src/iM.SSO.Api/Features/Auth/AuthEndpoints.cs`
- Create: `src/iM.SSO.Api/Features/Auth/AuthMappings.cs`
- Modify: `src/iM.SSO.Api/Extensions/FeatureServiceExtensions.cs`
- Delete: `src/iM.SSO.Api/Features/Auth/AuthEndpointGroup.cs`
- Delete: `src/iM.SSO.Api/Features/Auth/AuthDtos.cs`
- Test: `tests/iM.SSO.Api.Tests/AuthEndpointsTests.cs`

**Interfaces:**
- Consumes: `AppDbContext`, `IPasswordHasher<User>`, `IOperatorTokenService`, `IPermissionResolver`, `CurrentUserAccessor`, `TokenResponse`
- Produces: `AuthEndpoints : IEndpointGroup`; handlers `SignInHandler`, `RefreshHandler`, `SignInWithTokenHandler`, `SignOutHandler`, `MeHandler`, `ForgotPasswordHandler`, `ResetPasswordHandler`

Keep every `WithName`, summary, description, `AllowAnonymous` on sign-out, `RequireAuthorization` on Me, and `Produces` metadata from the current `AuthEndpointGroup`.

- [ ] **Step 1: Run existing Auth tests (they should still pass before the rewrite)**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter AuthEndpointsTests --nologo`
Expected: PASS

- [ ] **Step 2: Add shared mapping and request/response types**

`AuthMappings.cs`:

```csharp
using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Features.Auth;

public sealed record TokenResponse(string AccessToken, string RefreshToken, int ExpiresIn);

public static class AuthMappings
{
    public static TokenResponse ToResponse(TokenPairResult pair) =>
        new(pair.AccessToken, pair.RefreshToken, pair.ExpiresIn);
}
```

Create request/response records in their slice folders, matching current DTO names and shapes:

- `SignIn/SignInRequest.cs`: `public sealed record SignInRequest(string Email, string Password);`
- `Refresh/RefreshRequest.cs`: `public sealed record RefreshRequest(string RefreshToken);`
- `SignInWithToken/SignInWithTokenRequest.cs`: `public sealed record SignInWithTokenRequest(string AccessToken);`
- `ForgotPassword/ForgotPasswordRequest.cs`: `public sealed record ForgotPasswordRequest(string Email);`
- `ResetPassword/ResetPasswordRequest.cs`: `public sealed record ResetPasswordRequest(string Token, string Password);`
- `Me/MeResponse.cs`: `public sealed record MeResponse(string Id, string Email, string Name, IReadOnlyList<string> Permissions);`
- `SignOut/SignOutResponse.cs`: `public sealed record SignOutResponse(bool Success);`

Namespaces: `iM.SSO.Api.Features.Auth` so existing tests that use `TokenResponse` / `MeResponse` keep compiling. Slice folders do not get their own namespaces.

- [ ] **Step 3: Add validators that do not change status codes**

Each validator is an `AbstractValidator<TRequest>` with **no rules**. Empty validators keep the filter in the pipeline without turning current `401`/`200`/`501` cases into `400`.

Example `SignIn/SignInValidator.cs`:

```csharp
using FluentValidation;

namespace iM.SSO.Api.Features.Auth;

public sealed class SignInValidator : AbstractValidator<SignInRequest>
{
}
```

Repeat for `RefreshValidator`, `SignInWithTokenValidator`, `ForgotPasswordValidator`, `ResetPasswordValidator`.

- [ ] **Step 4: Add handlers with the current business logic**

`SignIn/SignInHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Auth;

public sealed class SignInHandler(
    AppDbContext db,
    IPasswordHasher<User> hasher,
    IOperatorTokenService tokens)
{
    public async Task<TokenResponse?> HandleAsync(SignInRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return null;
        }

        var normalized = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return null;
        }

        var verify = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verify == PasswordVerificationResult.Failed)
        {
            return null;
        }

        user.LastLoginAt = DateTimeOffset.UtcNow;
        user.UpdatedAt = user.LastLoginAt.Value;
        await db.SaveChangesAsync(cancellationToken);

        var pair = await tokens.IssueAsync(user, cancellationToken: cancellationToken);
        return AuthMappings.ToResponse(pair);
    }
}
```

`Refresh/RefreshHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Features.Auth;

public sealed class RefreshHandler(IOperatorTokenService tokens)
{
    public async Task<TokenResponse?> HandleAsync(RefreshRequest request, CancellationToken cancellationToken)
    {
        var pair = await tokens.RotateAsync(request.RefreshToken, cancellationToken);
        return pair is null ? null : AuthMappings.ToResponse(pair);
    }
}
```

`SignInWithToken/SignInWithTokenHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Features.Auth;

public sealed class SignInWithTokenHandler(IOperatorTokenService tokens)
{
    public async Task<TokenResponse?> HandleAsync(SignInWithTokenRequest request, CancellationToken cancellationToken)
    {
        var pair = await tokens.ReissueFromAccessAsync(request.AccessToken, cancellationToken);
        return pair is null ? null : AuthMappings.ToResponse(pair);
    }
}
```

`SignOut/SignOutHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Features.Auth;

public sealed class SignOutHandler(IOperatorTokenService tokens)
{
    public Task<bool> HandleAsync(string accessToken, CancellationToken cancellationToken) =>
        tokens.RevokeSessionAsync(accessToken, cancellationToken);
}
```

`Me/MeHandler.cs`:

```csharp
using iM.SSO.Infrastructure.Identity;
using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Auth;

public sealed class MeHandler(AppDbContext db, IPermissionResolver permissionResolver)
{
    public async Task<MeResponse?> HandleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return null;
        }

        var permissions = await permissionResolver.GetEffectivePermissionsAsync(user.Id, cancellationToken);
        return new MeResponse(user.Id.ToString(), user.Email, user.DisplayName, permissions);
    }
}
```

`ForgotPassword/ForgotPasswordHandler.cs`:

```csharp
namespace iM.SSO.Api.Features.Auth;

public sealed class ForgotPasswordHandler
{
    public Task HandleAsync(ForgotPasswordRequest request, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
```

`ResetPassword/ResetPasswordHandler.cs`:

```csharp
namespace iM.SSO.Api.Features.Auth;

public sealed class ResetPasswordHandler
{
    public Task HandleAsync(ResetPasswordRequest request, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
```

- [ ] **Step 5: Add slice endpoints**

`SignIn/SignInEndpoint.cs`:

```csharp
using iM.SSO.Api.Infrastructure;

namespace iM.SSO.Api.Features.Auth;

public static class SignInEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-in", HandleAsync)
            .WithName("SignIn")
            .WithSummary("Operator email/password sign-in")
            .WithDescription(
                "Authenticates an operator with email and password. Returns access + refresh tokens only. " +
                "Call Me for profile, roles, and permissions. 401 if credentials are invalid or the user is blocked.")
            .AddEndpointFilter<ValidationEndpointFilter<SignInRequest>>()
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        SignInRequest request,
        SignInHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(request, cancellationToken);
        return response is null ? Results.Unauthorized() : Results.Ok(response);
    }
}
```

`Refresh/RefreshEndpoint.cs`:

```csharp
using iM.SSO.Api.Infrastructure;

namespace iM.SSO.Api.Features.Auth;

public static class RefreshEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/refresh", HandleAsync)
            .WithName("Refresh")
            .WithSummary("Refresh access token")
            .WithDescription(
                "Exchanges a valid refresh token for a new access + refresh token pair. " +
                "401 if the refresh token is missing, expired, or revoked.")
            .AddEndpointFilter<ValidationEndpointFilter<RefreshRequest>>()
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        RefreshRequest request,
        RefreshHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(request, cancellationToken);
        return response is null ? Results.Unauthorized() : Results.Ok(response);
    }
}
```

`SignInWithToken/SignInWithTokenEndpoint.cs`:

```csharp
using iM.SSO.Api.Infrastructure;

namespace iM.SSO.Api.Features.Auth;

public static class SignInWithTokenEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-in-with-token", HandleAsync)
            .WithName("SignInWithToken")
            .WithSummary("Sign in with one-time / invite token")
            .WithDescription(
                "Completes sign-in using a short-lived invite or magic token. Returns access + refresh tokens. " +
                "401 if the token is invalid or spent.")
            .AddEndpointFilter<ValidationEndpointFilter<SignInWithTokenRequest>>()
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        SignInWithTokenRequest request,
        SignInWithTokenHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(request, cancellationToken);
        return response is null ? Results.Unauthorized() : Results.Ok(response);
    }
}
```

`SignOut/SignOutEndpoint.cs`:

```csharp
namespace iM.SSO.Api.Features.Auth;

public static class SignOutEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-out", HandleAsync)
            .WithName("SignOut")
            .WithSummary("Sign out and revoke refresh session")
            .WithDescription(
                "Revokes the current refresh session when a refresh token is supplied. " +
                "AllowAnonymous so clients can clear local state even without a valid access token.")
            .AllowAnonymous()
            .Produces<SignOutResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        HttpContext http,
        SignOutHandler handler,
        CancellationToken cancellationToken)
    {
        var header = http.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Unauthorized();
        }

        var accessToken = header["Bearer ".Length..].Trim();
        var revoked = await handler.HandleAsync(accessToken, cancellationToken);
        return revoked ? Results.Ok(new SignOutResponse(true)) : Results.Unauthorized();
    }
}
```

`Me/MeEndpoint.cs`:

```csharp
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Auth;

public static class MeEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/me", HandleAsync)
            .WithName("Me")
            .WithSummary("Current operator profile")
            .WithDescription(
                "Returns the authenticated operator: id, email, display name, role names, and effective permission keys " +
                "(union of role + user permissions). Requires Bearer access token.")
            .RequireAuthorization()
            .Produces<MeResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        CurrentUserAccessor currentUser,
        MeHandler handler,
        CancellationToken cancellationToken)
    {
        if (!currentUser.TryGetUserId(out var userId))
        {
            return Results.Unauthorized();
        }

        var response = await handler.HandleAsync(userId, cancellationToken);
        return response is null ? Results.Unauthorized() : Results.Ok(response);
    }
}
```

`ForgotPassword/ForgotPasswordEndpoint.cs`:

```csharp
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Auth;

public static class ForgotPasswordEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/forgot-password", HandleAsync)
            .WithName("ForgotPassword")
            .WithSummary("Request password reset email")
            .WithDescription(
                "Starts the forgot-password flow for the given email. Always returns 200 to avoid account enumeration. " +
                "Email delivery may be stubbed in development.")
            .AddEndpointFilter<ValidationEndpointFilter<ForgotPasswordRequest>>()
            .Produces(StatusCodes.Status200OK);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] ForgotPasswordRequest request,
        ForgotPasswordHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(request, cancellationToken);
        return Results.Ok();
    }
}
```

`ResetPassword/ResetPasswordEndpoint.cs`:

```csharp
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Auth;

public static class ResetPasswordEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/reset-password", HandleAsync)
            .WithName("ResetPassword")
            .WithSummary("Reset password with token")
            .WithDescription(
                "Completes password reset using a reset token and new password. " +
                "Currently returns 501 Not Implemented until the email reset pipeline is wired.")
            .AddEndpointFilter<ValidationEndpointFilter<ResetPasswordRequest>>()
            .Produces(StatusCodes.Status501NotImplemented);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] ResetPasswordRequest request,
        ResetPasswordHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(request, cancellationToken);
        return Results.StatusCode(StatusCodes.Status501NotImplemented);
    }
}
```

- [ ] **Step 6: Add `AuthEndpoints` and register handlers**

```csharp
using iM.SSO.Api.Common.Extensions;

namespace iM.SSO.Api.Features.Auth;

public sealed class AuthEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("OperatorAuth");
        SignInEndpoint.Map(group);
        RefreshEndpoint.Map(group);
        SignInWithTokenEndpoint.Map(group);
        SignOutEndpoint.Map(group);
        MeEndpoint.Map(group);
        ForgotPasswordEndpoint.Map(group);
        ResetPasswordEndpoint.Map(group);
    }
}
```

Register handlers in `AddApiFeatures`:

```csharp
services.AddScoped<SignInHandler>();
services.AddScoped<RefreshHandler>();
services.AddScoped<SignInWithTokenHandler>();
services.AddScoped<SignOutHandler>();
services.AddScoped<MeHandler>();
services.AddScoped<ForgotPasswordHandler>();
services.AddScoped<ResetPasswordHandler>();
```

Add `using iM.SSO.Api.Features.Auth;`.

Delete `AuthEndpointGroup.cs` and `AuthDtos.cs`.

- [ ] **Step 7: Run Auth tests**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter AuthEndpointsTests --nologo`
Expected: PASS, including `SignIn_success_returns_three_token_fields_only`, `SignIn_bad_password_returns_401`, `Me_returns_admin_wildcard_permissions`, `SignOut_invalidates_refresh`

- [ ] **Step 8: Run the full suite**

Run: `dotnet test iM.SSO.slnx --nologo`
Expected: PASS

- [ ] **Step 9: Run `graphify update .`**

- [ ] **Step 10: Commit only if the user asked**

---

### Task 8: README, warnings flag, final verification

**Files:**
- Modify: `README.md`
- Modify: `Directory.Build.props` only if the build is warning-free
- Modify: `src/iM.SSO.Api/Program.cs` usings if anything still points at old namespaces

**Interfaces:**
- Consumes: completed layout
- Produces: documented solution tree; optional `TreatWarningsAsErrors`

- [ ] **Step 1: Update README solution layout**

Replace the Solution layout block with:

```
iM.SSO.slnx
├── Directory.Build.props
├── src/iM.SSO.Api              # HTTP host, Features
├── src/iM.SSO.Infrastructure   # EF, cache, tokens
├── src/iM.SSO.Shared           # permissions, error keys
├── src/iM.SSO.Migrator         # CI EF migrations
├── src/iM.SSO.AppHost          # Aspire orchestrator (dev)
├── src/iM.SSO.ServiceDefaults  # health, OTEL, resilience
├── src/iM.SSO.Web              # Fuse admin UI (Angular; not in .slnx)
├── src/iM.SSO.Auth             # End-user Auth UI (Angular; not in .slnx)
└── tests/iM.SSO.Api.Tests
```

Add one sentence: Auth uses Endpoint → Handler slices; Admin and EndUsers still use endpoint groups until the next pass. Local AppHost still migrates and seeds. Migrator applies migrations only.

- [ ] **Step 2: Check warnings**

Run: `dotnet build iM.SSO.slnx --nologo -warnaserror`
If this PASSes, add `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` to `Directory.Build.props`.
If it FAILs, leave the flag off and keep the warning list in the task notes.

- [ ] **Step 3: Full test run**

Run: `dotnet test iM.SSO.slnx --nologo`
Expected: PASS

- [ ] **Step 4: Run `graphify update .`**

- [ ] **Step 5: Commit only if the user asked**

---

## Spec coverage

| Spec item | Task |
|-----------|------|
| Directory.Build.props, new projects | 2 |
| Shared permissions/errors | 3 |
| Infrastructure move | 4 |
| Migrator, no seed | 5 |
| Local API still migrates/seeds | 4 (`OperatorDbInitializer` stays on Api startup) |
| Validation filter + CurrentUserAccessor | 6 |
| Auth full slices | 7 |
| Admin/EndUsers stay endpoint groups | 4 (usings only) |
| Existing tests + HTTP contract | 1, 4, 7, 8 |
| README | 8 |
| Worker / Admin slice conversion | out of scope |
