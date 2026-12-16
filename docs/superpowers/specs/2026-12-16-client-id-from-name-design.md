# Auto Client ID from Name — Design

**Date:** 2026-12-16  
**Status:** approved  
**Approach:** On create, live slug Client ID from Name until the operator edits Client ID themselves

## Intent

Speed up registering an OAuth application client: typing the display name fills `clientId` automatically, while still allowing a chosen id.

## Goals

- Create-form only: as Name changes, fill Client ID with a slug
- Stop auto-fill after the first manual Client ID edit in that dialog
- Empty Name → empty Client ID (unless Client ID was typed)

## Non-goals

- Changing Client ID on edit/archive (field stays locked)
- Backend generating `clientId` when omitted
- Auto-retry / suffix on 409 collisions

## Behavior

| Event | Client ID |
|--------|-----------|
| Name typed/changed, Client ID not yet manually edited | Set to `slug(name)` |
| Operator types in Client ID | Keep their value; stop syncing from Name |
| Name cleared, still auto mode | Clear Client ID |
| Edit existing client | Unchanged (disabled) |

Collision: API 409; operator can change Client ID and save again.

## Slug rules

`slug(name)`:

1. Trim
2. Lowercase (invariant / `toLowerCase`)
3. Replace any run of non `[a-z0-9]` with `-`
4. Collapse repeated `-`
5. Strip leading/trailing `-`
6. Truncate to 128 characters, then strip trailing `-` again

Examples: `HR Portal` → `hr-portal`; `  One.ID  ` → `one-id`.

Characters outside ASCII letters/digits (including non-Latin names) are stripped; if the result is empty, Client ID stays empty in auto mode.

## Implementation notes

- `src/iM.SSO.Web/src/app/modules/admin/system/clients/pages/client-form.component.ts`
- Formly `name` `hooks.onInit` / valueChanges: if create and `!clientIdManuallyEdited`, set `clientId` via slug
- Formly `clientId` valueChanges: if the control is dirty from user input, set `clientIdManuallyEdited = true`
- Do not mark Client ID dirty when applying the slug (so create validation still works)
- Optional unit test for the slug helper

## Success criteria

- Create: typing `HR Portal` shows `hr-portal` in Client ID without extra clicks
- Editing Client ID then changing Name does not overwrite Client ID
- Edit dialog: Client ID still locked
- Save still sends the (possibly auto) Client ID the operator sees
