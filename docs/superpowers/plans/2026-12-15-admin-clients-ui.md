# Admin Application Clients UI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fuse admin UI for `/api/admin/clients` — list/archive, create/edit dialog, one-time secret modal, nav + `clients.read` / `clients.manage` gates — mirroring Admins/Roles.

**Architecture:** System module `clients/` with `ClientGridService` + list/form components over Orval `AdminClientsService`. Create/rotate open a dedicated secret dialog (Copy + dismiss); secret never stored in the form model.

**Tech Stack:** Angular (Fuse), PrimeNG DynamicDialog, Formly, Transloco, Orval-generated API client

**Spec:** `docs/superpowers/specs/2026-12-15-admin-clients-ui-design.md`  
**API:** `docs/superpowers/specs/2026-12-15-admin-clients-design.md`

## Global Constraints

- Mirror Admins/Roles under `modules/admin/system/clients/` — no new UX language
- Secret plaintext only in the secret modal after create/rotate; never in list/form model after close
- Redirect URIs: textarea, one URI per line
- Permissions: `clients.read` list/view; `clients.manage` mutate
- No OAuth protocol UI; no events
- Commit only if user asks; `graphify update .` after code changes

## Review Focus

- Create → secret modal with Copy; form model has no `clientSecret` — Task 3–4
- Rotate on edit → new secret modal — Task 3–4
- Archive + repair works — Task 2–3
- Write buttons hidden without `clients.manage` — Task 2–3
- Orval clients committed and exported from `app/api` — Task 1

## File structure

| Path | Role |
|------|------|
| `openapi/openapi.json` + `api/generated/admin-clients/*` + models | Orval client (may already be uncommitted) |
| `clients/common/client-grid.service.ts` | Pagination/archive via Orval |
| `clients/pages/clients-list.component.ts/.html` | Grid + permission gate |
| `clients/pages/client-form.component.ts/.html` | Formly create/edit + rotate |
| `clients/pages/client-secret-dialog.component.ts/.html` | One-time secret + Copy |
| `system.routes.ts` | `/clients` routes |
| `core/navigation/navigation.ts` | Nav entries (all variants) |
| `assets/i18n/en.json` (+ `tr.json` if present) | `admin.system.clients.*` |

---

### Task 1: Commit Orval AdminClients client

**Files:**
- Modify/stage: `src/iM.SSO.Web/openapi/openapi.json`
- Create/stage: `src/iM.SSO.Web/src/app/api/generated/admin-clients/**`
- Create/stage: `src/iM.SSO.Web/src/app/api/generated/models/client*.ts`, `tableQueryResponseOfClientResponse.ts`
- Modify: `src/iM.SSO.Web/src/app/api/generated/index.ts`, `models/index.ts`

**Interfaces:**
- Produces: `AdminClientsService` with `paginateClients`, `paginateArchivedClients`, `getClient`, `getArchivedClient`, `createClient` → `ClientSecretResponse`, `updateClient`, `deleteClient`, `repairClient`, `rotateClientSecret` → `ClientSecretResponse`
- Exported from `app/api` like `AdminOperatorsService` / `AdminRolesService`

- [ ] **Step 1: Ensure OpenAPI includes AdminClients** — If stubs incomplete, run from `src/iM.SSO.Web`: `npm run api:generate` (or regenerate openapi then orval). Verify `createClient` / `rotateClientSecret` return types include `clientSecret`.

- [ ] **Step 2: Confirm barrel exports** — `generated/index.ts` and `models/index.ts` export admin-clients + client models.

- [ ] **Step 3: Smoke** — TypeScript compiles referencing `AdminClientsService` (or `ng build` / project test compile).

- [ ] **Step 4: Commit Orval artifacts** (when user allows commits) — message like `Add Orval AdminClients API client.`

---

### Task 2: Grid service, routes, nav, i18n skeleton

**Files:**
- Create: `src/iM.SSO.Web/src/app/modules/admin/system/clients/common/client-grid.service.ts`
- Create: `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/clients-list.component.ts`
- Create: `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/clients-list.component.html`
- Modify: `src/iM.SSO.Web/src/app/modules/admin/system/system.routes.ts`
- Modify: `src/iM.SSO.Web/src/app/core/navigation/navigation.ts` (all four nav arrays)
- Modify: `src/iM.SSO.Web/src/assets/i18n/en.json` (+ `tr.json` parallel keys)

**Interfaces:**
- Consumes: `AdminClientsService`, `ClientResponse`, `toTableQuery`, `GridService`
- Produces: list at `/clients` with `canRead` / `canWrite` for `clients.read` / `clients.manage`

**`ClientGridService`** (mirror `RoleGridService`):

```typescript
@Injectable()
export class ClientGridService extends GridService<ClientResponse> {
  private readonly api = inject(AdminClientsService)

  override getAllData(params: TableQueryDTO, isArchiveView: boolean): Observable<GridResponse<ClientResponse>> {
    const body = toTableQuery(params) as TableQueryRequest
    const request$ = isArchiveView ? this.api.paginateArchivedClients(body) : this.api.paginateClients(body)
    return request$.pipe(
      map((response) => ({
        count: Number(response.count ?? 0),
        data: Array.isArray(response.data) ? response.data : [],
      })),
    )
  }
}
```

**List component:** Extend `BaseTableComponent<ClientResponse>`; `formComponent = ClientFormComponent` (stub ok until Task 3 — or empty dialog until Task 3 lands in same branch); columns per spec; filter search field; `canRead` / `canWrite` computeds; `isEnabled` as tag template like admins’ blocked tag.

**Routes:**

```typescript
{ path: 'clients', component: ClientsListComponent },
{ path: 'clients/:id', redirectTo: 'clients' },
```

**Nav:** Add item `id: 'clients'`, title `Clients`, icon e.g. `heroicons_outline:cube` or `key`, link `/clients` beside roles in every nav export.

**i18n:** Add `admin.system.clients` block parallel to `admins` (title, addNew, create, edit, search, fields, secret modal strings, rotate, delete, enabled/disabled labels).

- [ ] **Step 1: Implement grid + list (form can be Task 3 placeholder) + routes + nav + i18n**
- [ ] **Step 2: Manually open `/clients` as admin — list loads (empty OK); no-permission message without `clients.read`**
- [ ] **Step 3: `graphify update .`**

---

### Task 3: Form + secret dialog + rotate

**Files:**
- Create: `clients/pages/client-form.component.ts/.html`
- Create: `clients/pages/client-secret-dialog.component.ts/.html`
- Modify: list if needed to open secret dialog from create close result

**Interfaces:**
- Consumes: `AdminClientsService`, `ClientCreateRequest`, `ClientUpdateRequest`, `ClientSecretResponse`, `DialogService`
- Form model: `{ id?, clientId, name, redirectUrisText, requestsPerSecond, isEnabled }` — **no** `clientSecret`
- `mapToModel`: join `redirectUris` with `\n`; create/update: split lines → `redirectUris[]`
- `create`: call `createClient`; on success open secret dialog with response, then close form `true`
- Edit: `updateClient`; button **Rotate secret** (manage only, not archive) → confirm → `rotateClientSecret` → secret dialog
- Archive view: read-only + repair via existing `BaseForm` / grid repair patterns (same as admins)

**Secret dialog data:** `{ clientId: string, clientSecret: string }`  
UI: monospace secret, Copy (`navigator.clipboard.writeText`), Transloco warning “shown once”, Close.

**Override `onSubmit` / create path:** `BaseFormComponent.create` returns `Observable<T>` but API create returns `ClientSecretResponse`. Prefer overriding `onSubmit` in `ClientFormComponent` for create branch so typing stays honest — do **not** cast secret into `ClientResponse` form model.

- [ ] **Step 1: Implement secret dialog component**
- [ ] **Step 2: Implement client form (fields, map URIs, create/update/delete/get, rotate)**
- [ ] **Step 3: Wire list `formComponent = ClientFormComponent`**
- [ ] **Step 4: Manual — create client → modal shows secret once; refresh list; rotate; archive/repair**
- [ ] **Step 5: `graphify update .`**

---

### Task 4: Polish + checklist

**Files:** any small fixes (i18n `tr.json`, EOF, button labels)

- [ ] **Step 1: Manual checklist**
  - [ ] Admin: create → copy secret → secret not in form reopen
  - [ ] Edit redirects / RPS / enabled
  - [ ] Rotate → new secret ≠ old
  - [ ] Archive → repair
  - [ ] Moderator with manage: same mutate path
  - [ ] Without `clients.manage`: no Add / save / rotate / delete
  - [ ] Without `clients.read`: warning message, no grid
- [ ] **Step 2: Optional** — tiny unit test for URI join/split helper if extracted; otherwise skip (match Admins FE depth)
- [ ] **Step 3: Done**

---

## Spec coverage checklist

| Spec item | Task |
|-----------|------|
| Orval AdminClients | 1 |
| List + archive + permissions | 2 |
| Nav + routes + i18n | 2 |
| Form fields + URI textarea | 3 |
| Secret modal create/rotate | 3 |
| Repair via archive flow | 3 |
| Manual verification | 4 |
| No OAuth protocol UI | (out of scope) |
