# Generated Client ID — Design

**Date:** 2026-12-16  
**Status:** approved  
**Approach:** Server assigns an opaque unique Client ID on create; admin does not type it; show ID and secret once with Copy on both

This supersedes admin-chosen `clientId` in `2026-12-15-admin-clients-design.md` and the name-slug auto-fill in `2026-12-16-client-id-from-name-design.md`.

## Intent

OAuth Client IDs must be unique. Admins should not invent them. The API generates a random ID the same way it generates the secret, so collisions are the server’s problem and the create form stays simple.

## Goals

- Generate Client ID on create: `imssocid-` + URL-safe random body
- Create request no longer includes `clientId`
- Hide Client ID on the create form; show it with the secret after save, Copy on both
- Keep Client ID unique, including archived rows
- Keep Client ID immutable after create
- Leave existing clients on their current IDs

## Non-goals

- Rewriting existing Client IDs to `imssocid-…`
- Name-based slugs, suffixes, or admin override of a generated ID
- Changing secret prefix (`imssocs-`) or hashing
- OAuth authorize/token protocol
- Regenerating Client ID on secret rotate

## Identifier format

`ClientIdGenerator.Create()`:

- Prefix: `imssocid-` (constant, stored as part of the ID)
- Body: 32 cryptographically random bytes, Base64, trim `=`, `+` → `-`, `/` → `_` (same encoding as `ClientSecretGenerator`)
- Store and return the generated string **as produced**. Do not trim-lowercase it. The random body is case-sensitive (`A` and `a` are different). Legacy IDs already in the database stay as stored.
- Unique index still applies to the full string
- Length is well under the existing 128-character `ClientId` max

Example shape: `imssocid-` followed by a URL-safe token. Tests assert prefix and `^imssocid-[A-Za-z0-9_-]+$`.

## Data model

Unchanged:

- `ApplicationClient.ClientId` remains required, max 128, unique across **all** rows including soft-deleted
- No migration solely for this change

Existing rows keep IDs such as `hr-portal`. New rows get `imssocid-…`. Both shapes are valid forever.

## API

Base: `/api/admin/clients`

### Create

`POST /` · `clients.manage` · success `ClientSecretResponse`

`ClientCreateRequest`:

```text
name, redirectUris[], requestsPerSecond, isEnabled?
```

No `clientId`. If a client still sends `clientId` in JSON, ignore it. Always persist a newly generated ID.

Flow:

1. Validate name, redirect URIs, RPS (unchanged)
2. Generate secret with `ClientSecretGenerator`
3. Generate Client ID with `ClientIdGenerator`
4. If `ClientId` already exists (`IgnoreQueryFilters`), generate again
5. Retry up to 5 times; if still colliding, return 500 (do not ask the admin to pick an ID)
6. Hash secret, save, return `{ id, clientId, clientSecret }`

Create no longer returns 409 for duplicate Client ID.

### Update

`PUT /{id}` · `clients.manage`

`ClientUpdateRequest` drops `ClientId`:

```text
name?, redirectUris?, requestsPerSecond?, isEnabled?
```

If JSON still contains `clientId`, ignore it. Stored Client ID never changes.

### Other routes

Unchanged: list, paginate, archive, get, repair, rotate-secret. Rotate returns the **existing** `clientId` and a **new** `clientSecret`. Rotate does not generate a new Client ID.

`ClientResponse` and `ClientSecretResponse` shapes stay the same. List/get still never include secret or hash.

## Admin UI

### Create form

- Remove the Client ID field
- Remove live slug-from-name (`client-id-slug.ts`, spec, and form wiring)
- Admin enters name, redirect URIs, RPS, enabled, then saves
- Create payload has no `clientId`

### Credentials modal (create and rotate)

- Show Client ID with a Copy button
- Show Client secret with a Copy button
- Keep the one-time secret warning
- Client ID remains visible later in list/edit; Copy on the ID is convenience

### Edit / archive / list

- Client ID stays visible and disabled on edit and archive
- List columns, search, and filters still use Client ID

Regenerate the Orval admin clients client after the DTO change.

## Errors

| Case | Result |
|------|--------|
| Missing name, bad redirect URIs, invalid RPS | 400, same messages as today |
| Update/get/delete/rotate/repair missing client | 404 |
| Create Client ID collision after 5 generates | 500 |
| Unauthenticated / missing permission | 401 / 403 as today |

The UI does not prompt the admin to choose another Client ID.

## Tests

Backend:

- `ClientIdGenerator`: prefix `imssocid-`, URL-safe body, two calls differ
- Create without `clientId` returns `clientId` starting with `imssocid-` and a secret starting with `imssocs-`
- Two creates get different Client IDs
- Update that includes `clientId` in the body leaves the stored ID unchanged
- Legacy client (pre-existing non-prefixed ID) still lists, gets, rotates, archives, and repairs
- Permission checks unchanged

Frontend:

- Create payload omits `clientId`
- Credentials modal Copy writes Client ID and secret independently

Drop tests that required the operator to supply `clientId` or that asserted 409 duplicate Client ID on create.

## Success criteria

- New client in admin UI: no Client ID field; after save the modal shows `imssocid-…` and `imssocs-…`, each copyable
- Database unique index still rejects a duplicate `ClientId`
- Existing clients keep old IDs and keep working in list/edit/rotate/archive/repair
- Name typing no longer fills a Client ID field
- Secret generation, hashing, and one-time display are unchanged
