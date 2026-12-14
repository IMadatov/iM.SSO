# Queryable dynamic filters (design)

**Status:** implemented  
**Date:** 2026-12-14

## Intent

Add **PrimeNG-style dynamic filters** to the slim `Common/Queryable` helpers so list endpoints accept a field → `{ value, matchMode }` map without the BaseCrud package.

## Why

Paging + sort are already generic. Admin grids (especially PrimeNG-like) send filters as a dictionary keyed by field name; matching that shape avoids a client adapter.

## Goals

- `QueryRequest.Filters` is a dictionary of field → filter metadata.
- `ApplyFilters` builds an AND of predicates EF can translate when possible.
- Unknown field / bad value / unsupported matchMode → skip that entry (same spirit as `ApplySort`).
- Unit tests for match modes + ignore-unknown-field.

## Non-goals

- Nested AND/OR groups, custom named rules, full PrimeNG package / `FilterMetadata[]` multi-condition per field in v1 (single metadata per field).
- Nested navigation paths (`Roles.Name`).
- OData / RSQL / GraphQL `where`.
- `in` / `notIn` / `after` / `before` in v1.

## Anti-goals

- Arbitrary client expressions.
- Filtering after projection by default. Prefer filter → sort → `Select` → page.

## Approaches considered

| | Approach | Trade-off |
|---|----------|-----------|
| A | Search + slice `Where` | Not dynamic |
| B | Flat `[{ field, op, value }]` | Dynamic; not grid-native |
| **1 (chosen)** | PrimeNG map `filters[field] = { value, matchMode }` | Dynamic + grid-friendly; one condition per field in v1 |
| C | Typed DTOs per feature | Not dynamic |
| 5 | B/1 + allowlist | Safer; can add later without changing wire shape |

## Design

### Models

```csharp
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FilterMatchMode
{
    Equals, NotEquals, Contains, StartsWith, EndsWith,
    Gt, Gte, Lt, Lte, IsNull, IsNotNull,
}

public sealed class FilterMetadata
{
    public string? Value { get; init; }  // convert to property type
    public FilterMatchMode MatchMode { get; init; } = FilterMatchMode.Equals;
}

// QueryRequest:
public IReadOnlyDictionary<string, FilterMetadata>? Filters { get; init; }
// Search stays unused by helpers (slice or later ApplySearch)
```

### Supported match modes (v1)

| Mode | Notes |
|------|--------|
| `Equals` / `NotEquals` | Any convertible type |
| `Contains` / `StartsWith` / `EndsWith` | `string` properties only; else skip |
| `Gt` / `Gte` / `Lt` / `Lte` | Comparables after conversion |
| `IsNull` / `IsNotNull` | Ignore `Value` |

JSON uses camelCase enum names (`"contains"`, `"isNull"`, …). No string aliases (`eq`/`ne`).

### Behavior

1. `ApplyFilters(query, request.Filters)` ANDs each entry.
2. Dictionary key = property name (case-insensitive public instance). Missing → skip.
3. Convert `Value` via `Convert.ChangeType` / `DateTimeOffset.Parse` / enum parse. Failure → skip.
4. Invalid enum values fail at JSON bind (not at ApplyFilters).
5. Project+page overload: **filter → sort → Select → page**.

### Builder calls

- `Value` as `string?` for simple Minimal API / JSON binding.
- Skip unknown fields / bad values (no 400), matching sort.
- One `FilterMetadata` per field in v1 (not `FilterMetadata[]`).
- No allowlist in v1; can wrap later without changing the JSON shape.

## Example

```json
{
  "page": 1,
  "pageSize": 20,
  "sortBy": "UserName",
  "filters": {
    "userName": { "value": "admin", "matchMode": "contains" },
    "isActive": { "value": "true", "matchMode": "equals" }
  }
}
```

```csharp
var result = await db.Users
    .AsNoTracking()
    .ApplyFilters(request)
    .ApplySort(request)
    .Select(u => new UserListItem(u.Id, u.UserName))
    .ToPagedResultAsync(request, ct);
```

## Out of scope for implementer to invent

Wire shape, matchMode set, and skip-vs-throw are fixed above.
