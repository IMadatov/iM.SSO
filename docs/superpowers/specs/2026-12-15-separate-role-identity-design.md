# Separate Role from User (Identity RBAC) — Design

**Date:** 2026-12-15  
**Status:** approved  
**Approach:** Many-to-many `User` ↔ `Role`; permission keys from code catalog; assignments in `RolePermission` + `UserPermission`; full-stack admin Roles + Operators APIs wired to FE

## Intent

Keep the identity module focused: operators are identities; roles and permission assignments are first-class tables. Remove the string `User.Role` column.

## Goals

- `Role`, `UserRole`, `RolePermission`, `UserPermission` tables
- Effective permissions = union(role perms, user perms); any `*` → `["*"]`
- JWT + `GET auth/me` resolve from DB via `IPermissionResolver`
- `/api/admin/roles`, `/api/admin/permissions`, `/api/admin/admins` matching FE contracts
- Wire FE roles module; admin multi `roleIds`

## Non-goals

- UserPermission management UI
- ASP.NET Identity EF schema / end-user SSO
- Free-form permissions outside the code catalog

## Data model

- Remove `User.Role`
- `Role : EntityBase` — `Name`, `NormalizedName` (unique)
- `UserRole` — composite `(UserId, RoleId)`
- `RolePermission` — composite `(RoleId, Permission)`
- `UserPermission` — composite `(UserId, Permission)`
- Join tables: no soft-delete; soft-delete only on `Role` / `User`
- `Permission` values validated against `Permissions.Catalog` + `Permissions.All` (`*`)

## Auth

- Catalog gains `role.read`, `role.write` (and keeps existing keys)
- Remove runtime `Permissions.ByRole` / `ForRole`; seed uses former defaults only
- `IPermissionResolver` loads roles + both permission tables
- JWT: multiple role claims; permission claims from effective set
- `MeResponse.permissions` = effective set

## Admin APIs

Base: `/api/admin/...`

| Area | Paths | Auth |
|------|-------|------|
| Roles | CRUD + pagination/archive/repair on `admin/roles` | `role.read` / `role.write` |
| Permissions | `GET admin/permissions` → `[{ resource, actions }]` | `role.read` |
| Operators | CRUD + block / password / sessions / roleIds on `admin/admins` | `admin.read` / `admin.write` |

Role DTO: `{ id, name, permissions[], createdAt, updatedAt, deletedAt? }`  
Operator DTO: `roleIds[]` + embedded `roles`; `isBlocked` ↔ `!IsActive`

## Seed

| Role | Permissions |
|------|-------------|
| Admin | `*` |
| Moderator | `admin.read`, `clients.manage`, `events.read`, `role.read` |

Users `admin@example.com` / `moderator@example.com` linked via `UserRole`.

## FE

- Roles: existing `RoleService` / form / list against live API
- Admins: `roleId` → `roleIds` multi-select; list shows role names

## Success criteria

- No `User.Role` column
- Sign-in JWT and `me` reflect DB role/permission assignments
- Roles and operators admin UIs work against API
