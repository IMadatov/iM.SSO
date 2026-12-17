# EndUsers slice conversion — Design

**Date:** 2026-12-17  
**Status:** approved  
**Approach:** Convert EndUsers to the Auth folder pattern: `EndUsersEndpoints` plus a `Register` slice with Endpoint, Handler, Request, Response, and Validator. Keep the current `/api/end-users/register` HTTP contract.

## Intent

Auth already lives in per-use-case folders. EndUsers is the next module because it is one route and can prove the same layout before Admin is split. Existing status codes, JSON bodies, OpenAPI operation name, and tag stay the contract.

## Goals

- Replace `EndUsersEndpointGroup` with `EndUsersEndpoints` implementing `IEndpointGroup`
- Move registration into `Features/EndUsers/Register/`
- Use file-scoped namespaces that match folders
- Attach `ValidationEndpointFilter<RegisterRequest>` and a real FluentValidation validator
- Keep `POST /api/end-users/register` at 201 / 400 / 409 with the current JSON
- Keep existing `EndUserRegistrationTests` green
- Register `RegisterHandler` in `AddApiFeatures`
- Note the EndUsers slice layout in README

## Non-goals

- Converting Admin (`Admins`, `Clients`, `Roles`)
- Changing public HTTP contracts, including the 400 message `"Invalid registration payload."`
- Replacing `{ "error": "..." }` bodies with ProblemDetails
- End-user sign-in, tokens, Auth UI wiring, or `end_user_sign_in_logs`
- MediatR / per-handler interfaces
- New EF schema or migrations
- Changing operator `/api/auth/*`

## Decisions already made

| Topic | Decision |
|--------|----------|
| Next module | EndUsers, not Admin |
| Slice style | Full folder: Endpoint + Handler + Request + Response + Validator |
| Handler DI | Endpoint injects the concrete `RegisterHandler` |
| 400 contract | Keep exact current body and message |
| Validation | Real rules in the validator; uniqueness stays in the handler |
| Namespaces | Folder-aligned, file-scoped |

## Target layout

```
src/iM.SSO.Api/Features/EndUsers/
  EndUsersEndpoints.cs
  Register/
    RegisterEndpoint.cs
    RegisterHandler.cs
    RegisterRequest.cs
    RegisterResponse.cs
    RegisterValidator.cs
```

Remove after the slice exists:

- `Features/EndUsers/EndUsersEndpointGroup.cs`
- `Features/EndUsers/EndUserDtos.cs`

`EndUsersEndpoints` implements `IEndpointGroup` with a parameterless constructor, because discovery still uses `Activator.CreateInstance`. It maps `/api/end-users`, tag `EndUsers`, and calls `RegisterEndpoint.Map`.

Namespaces:

- `EndUsersEndpoints.cs` → `iM.SSO.Api.Features.EndUsers`
- Files under `Register/` → `iM.SSO.Api.Features.EndUsers.Register`

DTO names become `RegisterRequest` and `RegisterResponse`. JSON property names stay camelCase `userName`, `email`, `password`, `displayName`, `id`.

## Register template

`RegisterRequest` keeps nullable strings, matching today’s body:

```csharp
public sealed record RegisterRequest(
    string? UserName,
    string? Email,
    string? Password,
    string? DisplayName);
```

`RegisterResponse` keeps the current success shape:

```csharp
public sealed record RegisterResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);
```

`RegisterEndpoint` keeps:

- `POST /register`
- `WithName("RegisterEndUser")`
- Current summary and description
- `AllowAnonymous`
- `AddEndpointFilter<ValidationEndpointFilter<RegisterRequest>>()`
- `Produces<RegisterResponse>(201)`, `Produces(400)`, `Produces(409)`

The endpoint injects `RegisterRequest`, `RegisterHandler`, and `CancellationToken`. It returns the handler result as HTTP.

## Request flow

```
HTTP POST /api/end-users/register
  → RegisterEndpoint
  → ValidationEndpointFilter<RegisterRequest>
  → RegisterHandler
  → AppDbContext / IPasswordHasher<EndUser>
  → RegisterResponse
```

Endpoint responsibilities: bind HTTP, call the handler, map the handler outcome to the same `IResult` as today.

Handler responsibilities: current uniqueness checks, password hash, insert, Postgres unique-violation mapping, and success payload. The handler does not re-run payload validation.

## Validation

`RegisterValidator` trims each field the same way as today (`Trim()`, null becomes empty), then applies the current rules:

| Field | Rules after trim |
|--------|------------------|
| `userName` | length 3..128 |
| `email` | length 1..256, no spaces, exactly one `@` that is not first or last |
| `password` | length 8..200 |
| `displayName` | length 1..256 |

Every failed rule uses the message `"Invalid registration payload."` so `ValidationEndpointFilter` still returns:

```json
{ "error": "Invalid registration payload." }
```

with status 400.

The validator must not emit field-specific messages. Tests assert the current 400 text.

## Handler outcomes

The handler returns `RegisterOutcome`, not `IResult`:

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

The endpoint maps that outcome to HTTP:

| Outcome | HTTP |
|---------|------|
| `Created` set, `Conflict = None` | `201` `{ id, userName, email, displayName }` |
| `Conflict = UserName` | `409` `{ "error": "Username already exists.", "field": "userName" }` |
| `Conflict = Email` | `409` `{ "error": "Email already exists.", "field": "email" }` |

`RegisterOutcome` lives in `RegisterHandler.cs`.

Uniqueness queries keep `IgnoreQueryFilters()`. Duplicate username is checked before duplicate email, matching today. Postgres unique violations keep the current constraint-name mapping, then the fallback re-query.

Success still trims stored `UserName`, `Email`, and `DisplayName`. Password is hashed with `IPasswordHasher<EndUser>`. Registration does not issue tokens and does not write a sign-in log.

## Errors

Keep:

- Current status codes
- Current `{ "error": "..." }` bodies
- Current 409 `field` values
- No global exception middleware in this pass

## DI

`AddApiFeatures` registers `RegisterHandler` as scoped. FluentValidation already scans the API assembly, so `RegisterValidator` is picked up by `AddValidatorsFromAssemblyContaining<Program>()`.

## Testing

`EndUserRegistrationTests` remains the contract gate:

- Success returns 201, stores a hash, trims fields, writes no sign-in log, issues no tokens
- Invalid payloads return 400 with `"Invalid registration payload."`
- Duplicate username and email return 409 with the current `error` and `field`
- Soft-deleted username and email still return 409
- Operator `/api/auth/sign-in` still works after a registration

No new HTTP tests are required if the existing file still covers those cases. `dotnet test` on `iM.SSO.slnx` must pass.

## README

Update the solution-layout note so EndUsers is described as a slice like Auth. Admin remains endpoint groups until the next pass.

## Success criteria

- EndUsers lives in `EndUsersEndpoints` + `Register/`
- Namespaces match folders
- `/api/end-users/register` still returns the current 201 / 400 / 409 JSON
- Admin still uses `*EndpointGroup`
- Existing API tests pass
