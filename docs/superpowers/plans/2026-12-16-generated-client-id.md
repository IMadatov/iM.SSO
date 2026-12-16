# Generated Client ID Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The API generates opaque unique Client IDs (`imssocid-` + random) on create; admins never type them; the credentials modal shows Client ID and secret with Copy on both.

**Architecture:** Add `ClientIdGenerator` beside `ClientSecretGenerator`. `POST /api/admin/clients` ignores any supplied `clientId`, allocates a unique generated ID (retry up to 5), and returns it with the secret. Update never changes Client ID. The create form drops the Client ID field and name-slug; edit/archive keep the stored ID locked. Existing non-prefixed IDs stay valid.

**Tech Stack:** .NET 10 Minimal APIs, EF Core, xUnit + `AuthWebApplicationFactory`, Angular Fuse, Orval, Formly, PrimeNG dialog, Transloco, Karma/Jasmine

**Spec:** `docs/superpowers/specs/2026-12-16-generated-client-id-design.md`

## Global Constraints

- Prefix: `imssocid-` (constant, stored as part of the ID)
- Body: 32 cryptographically random bytes, Base64, trim `=`, `+` → `-`, `/` → `_` (same encoding as `ClientSecretGenerator`)
- Store and return the generated string **as produced**. Do not trim-lowercase it. The random body is case-sensitive (`A` and `a` are different). Legacy IDs already in the database stay as stored.
- Unique index on `ClientId` across **all** rows including soft-deleted; no migration solely for this change
- Create request: `name, redirectUris[], requestsPerSecond, isEnabled?` — no `clientId`; extra JSON `clientId` is ignored
- Create collision: retry generate up to 5 times; if still colliding, 500
- Update request drops `ClientId`; extra JSON `clientId` is ignored; stored ID never changes
- Secret prefix stays `imssocs-`; hashing and one-time secret display stay unchanged
- Rotate returns the existing `clientId` and a new `clientSecret`; do not generate a new Client ID
- Do not rewrite existing Client IDs to `imssocid-…`
- Commit only if the user asks; run `graphify update .` after code changes

## Review Focus

- Create without `clientId` returns `imssocid-…` and `imssocs-…` — Task 2
- Two creates get different Client IDs; create no longer 409s on a caller-supplied duplicate — Task 2
- Update body with `clientId` leaves the stored ID unchanged — Task 2
- Legacy `hr-portal` row still lists, gets, rotates, archives, repairs — Task 2
- Create form has no Client ID field; modal Copy writes ID and secret independently — Task 4–5

## File structure

| Path | Role |
|------|------|
| `src/iM.SSO.Api/Common/Security/ClientIdGenerator.cs` | Prefix + CSPRNG Client ID |
| `tests/iM.SSO.Api.Tests/ClientIdGeneratorTests.cs` | Generator unit tests |
| `src/iM.SSO.Api/Features/Admin/AdminDtos.cs` | Drop `ClientId` from create/update requests |
| `src/iM.SSO.Api/Features/Admin/ClientsEndpointGroup.cs` | Allocate ID on create; freeze ID on update |
| `tests/iM.SSO.Api.Tests/ClientsEndpointsTests.cs` | Lifecycle, uniqueness, legacy seed, ignore caller `clientId` |
| `src/iM.SSO.Web/openapi/openapi.json` + Orval generated clients | Regenerated DTOs without create/update `clientId` |
| `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-form.component.ts` | Hide Client ID on create; drop slug; omit `clientId` from payloads |
| `src/iM.SSO.Web/src/app/modules/admin/system/clients/common/client-id-slug.ts` | Delete |
| `src/iM.SSO.Web/src/app/modules/admin/system/clients/common/client-id-slug.spec.ts` | Delete |
| `src/iM.SSO.Web/src/app/modules/admin/system/clients/common/client-requests.ts` | Create/update payload builders (testable, no `clientId`) |
| `src/iM.SSO.Web/src/app/modules/admin/system/clients/common/client-requests.spec.ts` | Payload omits `clientId` |
| `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-secret-dialog.component.ts/.html` | Copy on Client ID and secret |
| `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-secret-dialog.component.spec.ts` | Copy writes ID and secret independently |
| `src/iM.SSO.Web/src/assets/i18n/en.json`, `tr.json` | `secretModal.copyClientId` / keep secret copy label |

---

### Task 1: ClientIdGenerator

**Files:**
- Create: `src/iM.SSO.Api/Common/Security/ClientIdGenerator.cs`
- Create: `tests/iM.SSO.Api.Tests/ClientIdGeneratorTests.cs`
- Reference: `src/iM.SSO.Api/Common/Security/ClientSecretGenerator.cs`

**Interfaces:**
- Consumes: `System.Security.Cryptography.RandomNumberGenerator`
- Produces: `ClientIdGenerator.Prefix` = `"imssocid-"`; `ClientIdGenerator.MaxCreateAttempts` = `5`; `ClientIdGenerator.Create()` → `string` matching `^imssocid-[A-Za-z0-9_-]+$`

- [ ] **Step 1: Write the failing test**

Create `tests/iM.SSO.Api.Tests/ClientIdGeneratorTests.cs`:

```csharp
using iM.SSO.Api.Common.Security;

namespace iM.SSO.Api.Tests;

public sealed class ClientIdGeneratorTests
{
    [Fact]
    public void Create_returns_prefixed_url_safe_id()
    {
        var a = ClientIdGenerator.Create();
        var b = ClientIdGenerator.Create();
        Assert.False(string.IsNullOrWhiteSpace(a));
        Assert.NotEqual(a, b);
        Assert.StartsWith(ClientIdGenerator.Prefix, a);
        Assert.Equal("imssocid-", ClientIdGenerator.Prefix);
        Assert.Equal(5, ClientIdGenerator.MaxCreateAttempts);
        Assert.Matches("^imssocid-[A-Za-z0-9_-]+$", a);
        Assert.True(a.Length <= 128);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~ClientIdGeneratorTests --nologo`

Expected: FAIL, `ClientIdGenerator` not found.

- [ ] **Step 3: Write minimal implementation**

Create `src/iM.SSO.Api/Common/Security/ClientIdGenerator.cs`:

```csharp
using System.Security.Cryptography;

namespace iM.SSO.Api.Common.Security;

public static class ClientIdGenerator
{
    public const string Prefix = "imssocid-";
    public const int MaxCreateAttempts = 5;

    public static string Create()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        var body = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return Prefix + body;
    }
}
```

Do **not** lowercase the result.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~ClientIdGeneratorTests --nologo`

Expected: PASS

- [ ] **Step 5: Commit** (only if the user asks)

```bash
git add src/iM.SSO.Api/Common/Security/ClientIdGenerator.cs tests/iM.SSO.Api.Tests/ClientIdGeneratorTests.cs
git commit -m "$(cat <<'EOF'
Generate opaque OAuth client IDs with an imssocid- prefix.

EOF
)"
```

---

### Task 2: API create/update generate and freeze Client ID

**Files:**
- Modify: `src/iM.SSO.Api/Features/Admin/AdminDtos.cs` (`ClientCreateRequest`, `ClientUpdateRequest`)
- Modify: `src/iM.SSO.Api/Features/Admin/ClientsEndpointGroup.cs` (`CreateAsync`, `UpdateAsync`, remove `TryNormalizeClientId` if unused)
- Modify: `tests/iM.SSO.Api.Tests/ClientsEndpointsTests.cs`

**Interfaces:**
- Consumes: `ClientIdGenerator.Create()`, `ClientIdGenerator.Prefix`, `ClientIdGenerator.MaxCreateAttempts`, `ClientSecretGenerator.Prefix`
- Produces: `ClientCreateRequest(string Name, IReadOnlyList<string> RedirectUris, int RequestsPerSecond, bool? IsEnabled)`; `ClientUpdateRequest(string? Name, IReadOnlyList<string>? RedirectUris, int? RequestsPerSecond, bool? IsEnabled)`; create JSON `clientId` starts with `imssocid-`

- [ ] **Step 1: Rewrite the failing API tests**

Replace create/update/validation/moderator bodies in `tests/iM.SSO.Api.Tests/ClientsEndpointsTests.cs` so callers never send `clientId`. Keep `CreateAuthedClientAsync`, `AssertSecretAbsent`, and the permissions test.

Add usings:

```csharp
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
```

Replace `Admin_clients_full_lifecycle` create + get assertions and delete the recreate-after-archive 409 block. After create:

```csharp
var create = await client.PostAsJsonAsync("/api/admin/clients", new
{
    name = "HR Portal",
    redirectUris = new[] { "https://hr.example.gov/callback" },
    requestsPerSecond = 20,
    isEnabled = true,
});
Assert.Equal(HttpStatusCode.OK, create.StatusCode);
using var createdDoc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
var id = createdDoc.RootElement.GetProperty("id").GetString();
var generatedClientId = createdDoc.RootElement.GetProperty("clientId").GetString();
var initialSecret = createdDoc.RootElement.GetProperty("clientSecret").GetString();
Assert.False(string.IsNullOrWhiteSpace(id));
Assert.StartsWith(ClientIdGenerator.Prefix, generatedClientId);
Assert.Matches("^imssocid-[A-Za-z0-9_-]+$", generatedClientId);
Assert.StartsWith(ClientSecretGenerator.Prefix, initialSecret);
```

On get-by-id, assert `generatedClientId` instead of a caller-supplied id.

On rotate, also assert:

```csharp
Assert.Equal(generatedClientId, rotateDoc.RootElement.GetProperty("clientId").GetString());
```

After archive, create another client **without** `clientId` and expect `OK` (generated IDs do not collide with the archived row). Keep repair assertions.

Rename `Clients_validation_returns_400_or_409` to `Clients_validation_returns_400`. Drop `clientId` from the 400 bodies. Replace the duplicate-409 pair with:

```csharp
var first = await client.PostAsJsonAsync("/api/admin/clients", new
{
    name = "First",
    redirectUris = new[] { "https://example.com/callback" },
    requestsPerSecond = 10,
});
Assert.Equal(HttpStatusCode.OK, first.StatusCode);
using var firstDoc = await JsonDocument.ParseAsync(await first.Content.ReadAsStreamAsync());
var firstId = firstDoc.RootElement.GetProperty("clientId").GetString();

var second = await client.PostAsJsonAsync("/api/admin/clients", new
{
    name = "Second",
    redirectUris = new[] { "https://other.example/callback" },
    requestsPerSecond = 10,
});
Assert.Equal(HttpStatusCode.OK, second.StatusCode);
using var secondDoc = await JsonDocument.ParseAsync(await second.Content.ReadAsStreamAsync());
var secondId = secondDoc.RootElement.GetProperty("clientId").GetString();
Assert.StartsWith(ClientIdGenerator.Prefix, firstId);
Assert.StartsWith(ClientIdGenerator.Prefix, secondId);
Assert.NotEqual(firstId, secondId);
```

Add:

```csharp
[Fact]
public async Task Create_ignores_caller_supplied_client_id()
{
    var client = await CreateAuthedClientAsync();
    var create = await client.PostAsJsonAsync("/api/admin/clients", new
    {
        clientId = "caller-chosen-id",
        name = "Ignored Id",
        redirectUris = new[] { "https://example.com/callback" },
        requestsPerSecond = 10,
    });
    Assert.Equal(HttpStatusCode.OK, create.StatusCode);
    using var doc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
    var clientId = doc.RootElement.GetProperty("clientId").GetString();
    Assert.NotEqual("caller-chosen-id", clientId);
    Assert.StartsWith(ClientIdGenerator.Prefix, clientId);
}

[Fact]
public async Task Update_does_not_change_client_id()
{
    var client = await CreateAuthedClientAsync();
    var create = await client.PostAsJsonAsync("/api/admin/clients", new
    {
        name = "Frozen Id",
        redirectUris = new[] { "https://example.com/callback" },
        requestsPerSecond = 10,
    });
    Assert.Equal(HttpStatusCode.OK, create.StatusCode);
    using var createdDoc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
    var id = createdDoc.RootElement.GetProperty("id").GetString();
    var originalClientId = createdDoc.RootElement.GetProperty("clientId").GetString();

    var update = await client.PutAsJsonAsync($"/api/admin/clients/{id}", new
    {
        clientId = "mutated-id",
        name = "Frozen Id Updated",
    });
    Assert.Equal(HttpStatusCode.OK, update.StatusCode);
    using var updatedDoc = await JsonDocument.ParseAsync(await update.Content.ReadAsStreamAsync());
    Assert.Equal(originalClientId, updatedDoc.RootElement.GetProperty("clientId").GetString());
    Assert.Equal("Frozen Id Updated", updatedDoc.RootElement.GetProperty("name").GetString());
}

[Fact]
public async Task Legacy_client_id_still_lists_rotates_archives_and_repairs()
{
    var legacyId = Guid.NewGuid();
    const string legacyClientId = "hr-portal-legacy";
    await using (var scope = _factory.Services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationClient>>();
        var now = DateTimeOffset.UtcNow;
        var entity = new ApplicationClient
        {
            Id = legacyId,
            ClientId = legacyClientId,
            Name = "Legacy HR",
            RedirectUris = ["https://hr.example.gov/callback"],
            RequestsPerSecond = 10,
            IsEnabled = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        entity.ClientSecretHash = hasher.HashPassword(entity, "legacy-secret");
        db.ApplicationClients.Add(entity);
        await db.SaveChangesAsync();
    }

    var client = await CreateAuthedClientAsync();
    var get = await client.GetAsync($"/api/admin/clients/{legacyId}");
    Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    using var getDoc = await JsonDocument.ParseAsync(await get.Content.ReadAsStreamAsync());
    Assert.Equal(legacyClientId, getDoc.RootElement.GetProperty("clientId").GetString());

    var rotate = await client.PostAsync($"/api/admin/clients/{legacyId}/rotate-secret", null);
    Assert.Equal(HttpStatusCode.OK, rotate.StatusCode);
    using var rotateDoc = await JsonDocument.ParseAsync(await rotate.Content.ReadAsStreamAsync());
    Assert.Equal(legacyClientId, rotateDoc.RootElement.GetProperty("clientId").GetString());
    Assert.StartsWith(ClientSecretGenerator.Prefix, rotateDoc.RootElement.GetProperty("clientSecret").GetString());

    var delete = await client.DeleteAsync($"/api/admin/clients/{legacyId}");
    Assert.Equal(HttpStatusCode.OK, delete.StatusCode);

    var repair = await client.GetAsync($"/api/admin/clients/repair/{legacyId}");
    Assert.Equal(HttpStatusCode.OK, repair.StatusCode);

    var getAfterRepair = await client.GetAsync($"/api/admin/clients/{legacyId}");
    Assert.Equal(HttpStatusCode.OK, getAfterRepair.StatusCode);
}
```

Update `Clients_create_without_token_returns_401` and `Moderator_can_create_client` to omit `clientId`. Moderator test also asserts `clientId` starts with `ClientIdGenerator.Prefix`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter FullyQualifiedName~ClientsEndpointsTests --nologo`

Expected: FAIL (create still requires `clientId` / returns caller-normalized ids / update still accepts `clientId`).

- [ ] **Step 3: Drop ClientId from DTOs**

In `src/iM.SSO.Api/Features/Admin/AdminDtos.cs` replace the two records with:

```csharp
public sealed record ClientCreateRequest(
    string Name,
    IReadOnlyList<string> RedirectUris,
    int RequestsPerSecond,
    bool? IsEnabled);

public sealed record ClientUpdateRequest(
    string? Name,
    IReadOnlyList<string>? RedirectUris,
    int? RequestsPerSecond,
    bool? IsEnabled);
```

Leave `ClientResponse` and `ClientSecretResponse` unchanged. System.Text.Json ignores extra `clientId` on deserialize by default.

- [ ] **Step 4: Allocate generated IDs on create and freeze them on update**

In `CreateAsync`, delete the `TryNormalizeClientId` call and the 409 duplicate check. After RPS validation, insert:

```csharp
string? clientId = null;
for (var attempt = 0; attempt < ClientIdGenerator.MaxCreateAttempts; attempt++)
{
    var candidate = ClientIdGenerator.Create();
    var taken = await db.ApplicationClients.IgnoreQueryFilters()
        .AnyAsync(c => c.ClientId == candidate, cancellationToken);
    if (!taken)
    {
        clientId = candidate;
        break;
    }
}

if (clientId is null)
{
    return Results.Problem(
        statusCode: StatusCodes.Status500InternalServerError,
        title: "Could not allocate a unique client id.");
}
```

Keep secret generation, hash, and `ToSecretResponse`. Do not lowercase `clientId`.

In `UpdateAsync`, delete the entire `if (request.ClientId is not null)` block. Do not assign `client.ClientId`.

Delete `TryNormalizeClientId` after it has no remaining callers.

Update the create endpoint description to say the server assigns `clientId` and returns it with the plaintext secret once.

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter "FullyQualifiedName~ClientsEndpointsTests|FullyQualifiedName~ClientIdGeneratorTests|FullyQualifiedName~ClientSecretGeneratorTests" --nologo`

Expected: PASS

- [ ] **Step 6: Commit** (only if the user asks)

```bash
git add src/iM.SSO.Api/Features/Admin/AdminDtos.cs src/iM.SSO.Api/Features/Admin/ClientsEndpointGroup.cs tests/iM.SSO.Api.Tests/ClientsEndpointsTests.cs
git commit -m "$(cat <<'EOF'
Assign generated client IDs on create and keep them immutable.

EOF
)"
```

---

### Task 3: Regenerate OpenAPI and Orval clients

**Files:**
- Modify: `src/iM.SSO.Web/openapi/openapi.json`
- Modify: `src/iM.SSO.Web/src/app/api/generated/models/clientCreateRequest.ts`
- Modify: `src/iM.SSO.Web/src/app/api/generated/models/clientUpdateRequest.ts`
- Modify: other Orval outputs only if the generator rewrites them

**Interfaces:**
- Consumes: updated `ClientCreateRequest` / `ClientUpdateRequest` from Task 2
- Produces: TypeScript `ClientCreateRequest` with `name`, `redirectUris`, `requestsPerSecond`, `isEnabled` and **no** `clientId`; `ClientUpdateRequest` with optional `name`, `redirectUris`, `requestsPerSecond`, `isEnabled` and **no** `clientId`

- [ ] **Step 1: Export OpenAPI and run Orval**

From `src/iM.SSO.Web`:

```bash
npm run api:generate
```

Expected: command exits 0. `clientCreateRequest.ts` has no `clientId` field. `clientUpdateRequest.ts` has no `clientId` field. `clientSecretResponse.ts` still has `clientId` and `clientSecret`.

- [ ] **Step 2: Confirm generated create type**

`src/iM.SSO.Web/src/app/api/generated/models/clientCreateRequest.ts` must include:

```typescript
export interface ClientCreateRequest {
  name: string;
  redirectUris: string[];
  requestsPerSecond: number | string;
  isEnabled: boolean | null;
}
```

(Property order and JSDoc may differ; `clientId` must be absent.)

- [ ] **Step 3: Commit** (only if the user asks)

```bash
git add src/iM.SSO.Web/openapi/openapi.json src/iM.SSO.Web/src/app/api/generated
git commit -m "$(cat <<'EOF'
Regenerate admin clients API types without caller-supplied client IDs.

EOF
)"
```

---

### Task 4: Create form without Client ID or name-slug

**Files:**
- Create: `src/iM.SSO.Web/src/app/modules/admin/system/clients/common/client-requests.ts`
- Create: `src/iM.SSO.Web/src/app/modules/admin/system/clients/common/client-requests.spec.ts`
- Modify: `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-form.component.ts`
- Delete: `src/iM.SSO.Web/src/app/modules/admin/system/clients/common/client-id-slug.ts`
- Delete: `src/iM.SSO.Web/src/app/modules/admin/system/clients/common/client-id-slug.spec.ts`

**Interfaces:**
- Consumes: Orval `ClientCreateRequest` / `ClientUpdateRequest` from Task 3
- Produces: `splitRedirectUris`, `joinRedirectUris`, `toClientCreateRequest(data)`, `toClientUpdateRequest(data)` — create body has no `clientId`

- [ ] **Step 1: Write the failing payload test**

Create `client-requests.spec.ts`:

```typescript
import { toClientCreateRequest, toClientUpdateRequest } from './client-requests'

describe('client request builders', () => {
  it('omits clientId from the create payload', () => {
    const body = toClientCreateRequest({
      name: 'HR Portal',
      redirectUrisText: 'https://hr.example.gov/callback',
      requestsPerSecond: 20,
      isEnabled: true,
      clientId: 'should-not-be-sent',
    })
    expect(body).toEqual({
      name: 'HR Portal',
      redirectUris: ['https://hr.example.gov/callback'],
      requestsPerSecond: 20,
      isEnabled: true,
    })
    expect('clientId' in body).toBeFalse()
  })

  it('omits clientId from the update payload', () => {
    const body = toClientUpdateRequest({
      name: 'HR Portal',
      redirectUrisText: 'https://hr.example.gov/callback',
      requestsPerSecond: 20,
      isEnabled: false,
      clientId: 'imssocid-abc',
    })
    expect('clientId' in body).toBeFalse()
    expect(body.name).toBe('HR Portal')
  })
})
```

- [ ] **Step 2: Run test to verify it fails**

From `src/iM.SSO.Web`:

```bash
npx ng test --no-watch --browsers=ChromeHeadless --include='**/client-requests.spec.ts'
```

Expected: FAIL, cannot find `./client-requests`.

- [ ] **Step 3: Add request helpers and wire the form**

Create `client-requests.ts`:

```typescript
import { ClientCreateRequest, ClientUpdateRequest } from 'app/api'

export type ClientFormRequestModel = {
  clientId?: string
  name?: string
  redirectUrisText?: string
  requestsPerSecond?: number
  isEnabled?: boolean
}

export function splitRedirectUris(text: string | undefined): string[] {
  if (!text?.trim()) return []
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
}

export function joinRedirectUris(uris: string[] | undefined): string {
  return (uris ?? []).join('\n')
}

export function toClientCreateRequest(data: Partial<ClientFormRequestModel>): ClientCreateRequest {
  return {
    name: data.name!,
    redirectUris: splitRedirectUris(data.redirectUrisText),
    requestsPerSecond: data.requestsPerSecond ?? 1,
    isEnabled: data.isEnabled ?? true,
  }
}

export function toClientUpdateRequest(data: Partial<ClientFormRequestModel>): ClientUpdateRequest {
  return {
    name: data.name ?? null,
    redirectUris: splitRedirectUris(data.redirectUrisText),
    requestsPerSecond: data.requestsPerSecond ?? null,
    isEnabled: data.isEnabled ?? null,
  }
}
```

In `client-form.component.ts`:

- Remove `slugClientId` import, `clientIdManuallyEdited`, `applyingClientIdSlug`, `syncClientIdFromName`, and local `splitRedirectUris` / `joinRedirectUris`.
- Import helpers from `../common/client-requests`.
- Remove `AbstractControl` import if unused.
- In `initFormFields`, delete `autoSlugClientId` and name hooks.
- Include the Client ID field **only** when `this.isEditMode || this.isArchiveView`:

```typescript
...(this.isEditMode || this.isArchiveView
  ? [
      {
        key: 'clientId',
        type: 'input',
        props: {
          label: 'admin.system.clients.fields.clientId',
          required: false,
          maxLength: 128,
          disabled: true,
          translate: true,
        },
      } as const,
    ]
  : []),
```

Keep Name as the first field on create.

- `toCreateRequest` / `toUpdateRequest` delegate to the helpers.
- `onSubmit` create validation still requires at least one redirect URI.

Delete `client-id-slug.ts` and `client-id-slug.spec.ts`.

- [ ] **Step 4: Run payload tests**

```bash
npx ng test --no-watch --browsers=ChromeHeadless --include='**/client-requests.spec.ts'
```

Expected: PASS. `ng build` (or the same test compile) must not reference `slugClientId`.

- [ ] **Step 5: Commit** (only if the user asks)

```bash
git add src/iM.SSO.Web/src/app/modules/admin/system/clients
git commit -m "$(cat <<'EOF'
Stop collecting client IDs on the create form.

EOF
)"
```

---

### Task 5: Credentials modal Copy for Client ID and secret

**Files:**
- Modify: `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-secret-dialog.component.ts`
- Modify: `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-secret-dialog.component.html`
- Create: `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-secret-dialog.component.spec.ts`
- Modify: `src/iM.SSO.Web/src/assets/i18n/en.json`
- Modify: `src/iM.SSO.Web/src/assets/i18n/tr.json`

**Interfaces:**
- Consumes: `ClientSecretDialogData { clientId: string; clientSecret: string }`
- Produces: `onCopyClientId()` writes `data.clientId`; `onCopy()` writes `data.clientSecret`

- [ ] **Step 1: Write the failing dialog test**

Create `client-secret-dialog.component.spec.ts`:

```typescript
import { TestBed } from '@angular/core/testing'
import { provideTransloco, TranslocoLoader } from '@jsverse/transloco'
import { AdminFeedbackService } from 'app/shared/services/admin-feedback.service'
import { DynamicDialogConfig, DynamicDialogRef } from 'primeng/dynamicdialog'
import { of } from 'rxjs'
import { ClientSecretDialogComponent } from './client-secret-dialog.component'

class TestTranslocoLoader implements TranslocoLoader {
  getTranslation() {
    return of({})
  }
}

describe('ClientSecretDialogComponent copy', () => {
  let component: ClientSecretDialogComponent

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ClientSecretDialogComponent],
      providers: [
        provideTransloco({
          config: { availableLangs: ['en'], defaultLang: 'en' },
          loader: TestTranslocoLoader,
        }),
        { provide: DynamicDialogRef, useValue: { close: () => undefined } },
        {
          provide: DynamicDialogConfig,
          useValue: { data: { clientId: 'imssocid-abc', clientSecret: 'imssocs-secret' } },
        },
        { provide: AdminFeedbackService, useValue: { success: () => undefined, error: () => undefined } },
      ],
    }).compileComponents()

    const fixture = TestBed.createComponent(ClientSecretDialogComponent)
    component = fixture.componentInstance
    spyOn(navigator.clipboard, 'writeText').and.resolveTo()
  })

  it('copies the client id', async () => {
    await (component as unknown as { onCopyClientId: () => Promise<void> }).onCopyClientId()
    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('imssocid-abc')
  })

  it('copies the client secret', async () => {
    await (component as unknown as { onCopy: () => Promise<void> }).onCopy()
    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('imssocs-secret')
  })
})
```

If `onCopyClientId` is `protected`, keep the cast. Prefer leaving the methods `protected` to match the existing dialog.

- [ ] **Step 2: Run test to verify it fails**

```bash
npx ng test --no-watch --browsers=ChromeHeadless --include='**/client-secret-dialog.component.spec.ts'
```

Expected: FAIL (`onCopyClientId` missing) or compile error.

- [ ] **Step 3: Add Copy on Client ID**

In `client-secret-dialog.component.ts` add:

```typescript
protected async onCopyClientId(): Promise<void> {
  try {
    await navigator.clipboard.writeText(this.data.clientId)
    this.feedback.success('admin.system.clients.secretModal.copied')
  } catch {
    this.feedback.error('errors.server')
  }
}
```

Keep existing `onCopy()` for the secret.

In the HTML, replace the Client ID block with a row matching the secret layout: label, `<code>` with `data.clientId`, and a Copy button bound to `onCopyClientId` using `'admin.system.clients.secretModal.copyClientId'`. Keep the secret Copy button on `'admin.system.clients.secretModal.copy'`.

i18n:

- `en.json` `secretModal.copyClientId`: `"Copy client ID"`
- `tr.json` `secretModal.copyClientId`: `"İstemci kimliğini kopyala"`
- Keep existing `copy` / `copied` strings.

Widen the dialog only if the extra button wraps badly; default `width: '32rem'` can stay.

- [ ] **Step 4: Run dialog tests**

```bash
npx ng test --no-watch --browsers=ChromeHeadless --include='**/client-secret-dialog.component.spec.ts'
```

Expected: PASS

- [ ] **Step 5: Commit** (only if the user asks)

```bash
git add src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-secret-dialog.component.ts src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-secret-dialog.component.html src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-secret-dialog.component.spec.ts src/iM.SSO.Web/src/assets/i18n/en.json src/iM.SSO.Web/src/assets/i18n/tr.json
git commit -m "$(cat <<'EOF'
Copy generated client IDs from the credentials modal.

EOF
)"
```

---

### Task 6: Verify and refresh the graph

**Files:**
- Modify: none unless a previous task left a compile or test failure
- Graph: `graphify-out/` via `graphify update .`

**Interfaces:**
- Consumes: Tasks 1–5 complete
- Produces: green focused tests; create UI has no Client ID field

- [ ] **Step 1: Run backend tests**

```bash
dotnet test tests/iM.SSO.Api.Tests/iM.SSO.Api.Tests.csproj --filter "FullyQualifiedName~ClientsEndpointsTests|FullyQualifiedName~ClientIdGeneratorTests|FullyQualifiedName~ClientSecretGeneratorTests" --nologo
```

Expected: PASS

- [ ] **Step 2: Run frontend unit tests**

From `src/iM.SSO.Web`:

```bash
npx ng test --no-watch --browsers=ChromeHeadless --include='**/client-requests.spec.ts'
npx ng test --no-watch --browsers=ChromeHeadless --include='**/client-secret-dialog.component.spec.ts'
```

Expected: PASS. Confirm `client-id-slug.spec.ts` is gone.

- [ ] **Step 3: Update graphify**

From repo root: `graphify update .`

- [ ] **Step 4: Manual UI check** (when the Angular app and a rebuilt API are running)

Create a client: form has Name, Redirect URIs, RPS, Status — no Client ID. After save, modal shows `imssocid-…` and `imssocs-…`. Copy on each writes that value. Edit shows the same Client ID disabled. An older client still shows its legacy ID.

If the running API was not rebuilt, create still returns old IDs; rebuild/restart the API before this check.

- [ ] **Step 5: Commit** (only if the user asks)

```bash
git add -u
git commit -m "$(cat <<'EOF'
Verify generated client ID flow.

EOF
)"
```

Do not create an empty commit if Step 4 needed no code changes.
