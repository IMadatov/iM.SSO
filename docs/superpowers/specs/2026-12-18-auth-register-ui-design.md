# Auth UI end-user registration — Design

**Date:** 2026-12-18  
**Status:** approved  
**Approach:** `/register` page in `iM.SSO.Auth` with a reactive form and a small hand-written `RegisterApiService` that calls the existing `POST /api/end-users/register`; sign-in stays mock

## Intent

A department end-user can create their own account from the end-user Auth app (`src/iM.SSO.Auth`, port 4300). The register API already exists on `master`. This slice gives it a real page. Sign-in stays mock until the end-user sign-in API is finished.

## Goals

- Public `/register` route in `iM.SSO.Auth`
- Browser-side checks that match the API rules, with a message per field
- A confirm-password field that must match
- Calls `POST {apiUrl}/end-users/register` and handles `201`, `400`, `409`, and other failures
- After success, go to `/sign-in` with a success message and the username filled in
- Links between sign-in and register
- First unit tests in the Auth app (Karma + Jasmine)

## Non-goals

- Real sign-in (the end-user sign-in API is a separate slice)
- Hosting the Auth app in the Aspire AppHost
- Orval or any generated API client
- Changes to the register API or the admin app (`iM.SSO.Web`)
- Translations, show/hide password toggle, password strength meter

## Current state

- Routes: `''` → `sign-in`, `/sign-in` (mock), `/home`, `**` → `sign-in`
- `MockAuthService` accepts any non-empty username and password and stores a flag in `sessionStorage`
- No `provideHttpClient()`, no environment files, no spec files
- API CORS already allows any `localhost` origin, so `http://localhost:4300` can call `http://localhost:5241`

## API contract used

`POST /api/end-users/register`, anonymous, JSON camelCase.

Request:

```json
{ "userName": "pat", "email": "pat@example.com", "password": "password1", "displayName": "Pat" }
```

Responses:

- `201` → `{ "id", "userName", "email", "displayName" }`
- `400` → `{ "error": "Invalid registration payload." }`
- `409` → `{ "error": "Username already exists.", "field": "userName" }` or `{ "error": "Email already exists.", "field": "email" }`

The API trims every field, including the password, before validation and hashing.

## Page behavior

### Route

`/register`, declared before the `**` catch-all. Public, like `/sign-in`.

### Form

Reactive form (`ReactiveFormsModule`), same card style as the sign-in page. Every rule is checked on the trimmed value, the same way the API trims.

| Field | Control | Rule | Message |
|-------|---------|------|---------|
| Username | `userName` | Required, 3–128 characters | Username must be 3–128 characters. |
| Email | `email` | Required, at most 256, no spaces, exactly one `@`, text before and after it | Enter a valid email. |
| Display name | `displayName` | Required, 1–256 characters | Display name is required (up to 256 characters). |
| Password | `password` | Required, 8–200 characters | Password must be at least 8 characters. |
| Confirm password | `confirmPassword` | Equal to `password`, both trimmed | Passwords do not match. |

The password length message covers both bounds; a password longer than 200 characters shows the same message.

A field's message shows once the field is touched. Pressing submit marks every field touched, so all messages show. An invalid form never sends a request.

The submit button is disabled while the request is in progress. It is enabled again after any response.

### Sending

`RegisterApiService.register()` posts `userName`, `email`, `password`, and `displayName` as typed. The API does the trimming. `confirmPassword` is never sent.

### Responses

| Response | Result |
|----------|--------|
| `201` | Navigate to `/sign-in` with navigation state `{ registered: true, userName }` |
| `409`, `field = "userName"` | Under Username: "This username is already taken." |
| `409`, `field = "email"` | Under Email: "This email is already registered." |
| `400` | Above the button: the API `error` text |
| Anything else, including network failure | Above the button: "Could not create the account. Try again." |

A `409` field message clears when the user edits that field.

### Sign-in page changes

- Reads `history.state` on load. When `registered` is true, shows "Account created. Sign in." and fills the username input with `userName`.
- Navigation state does not survive a refresh, so the message and prefill disappear on reload.
- Adds a "Create an account" link to `/register`.
- Sign-in submit stays mock.

### Register page links

"Already have an account? Sign in" links to `/sign-in`.

## Files

New, under `src/iM.SSO.Auth/src`:

- `environments/environment.ts` — `apiUrl: '/api'`
- `environments/environment.development.ts` — `apiUrl: 'http://localhost:5241/api'`
- `app/core/register-api.service.ts` — `RegisterRequest`, `RegisterResponse`, `RegisterApiService.register()`
- `app/core/register-api.service.spec.ts`
- `app/pages/register/register.component.ts`, `.html`, `.scss`
- `app/pages/register/register.component.spec.ts`
- `app/pages/sign-in/sign-in.component.spec.ts`

Changed:

- `app/app.config.ts` — add `provideHttpClient()`
- `app/app.routes.ts` — add `/register`
- `app/pages/sign-in/sign-in.component.ts` and `.html` — register link, success message, username prefill
- `angular.json` — development configuration replaces `environment.ts` with `environment.development.ts`
- `src/iM.SSO.Auth/README.md` — register calls the real API; sign-in is still mock

## Tests

Karma + Jasmine, already configured in `angular.json`. Use `provideHttpClientTesting()` / `HttpTestingController` and a router spy or `provideRouter` with `Router.navigate` spied.

`register-api.service.spec.ts`:

- Posts to `{apiUrl}/end-users/register` with exactly `userName`, `email`, `password`, `displayName`

`register.component.spec.ts`:

- Each invalid field shows its message after submit, and no request is sent
- Password mismatch shows "Passwords do not match." and no request is sent
- Valid form sends one request without `confirmPassword`
- `201` navigates to `/sign-in` with state `{ registered: true, userName }`
- `409` `userName` shows the username message; `409` `email` shows the email message
- `400` shows the API `error` text
- `500` or a network error shows the generic message
- Submit button is disabled while the request is pending

`sign-in.component.spec.ts`:

- With `history.state = { registered: true, userName: 'pat' }`, shows the success message and fills the username
- Without that state, shows no message
- Has a link to `/register`

Manual check: run the API and `npm start` in the Auth app, register through the browser, and confirm the `end_users` row exists and the sign-in page shows the message and username.

## Success criteria

- A person can create an end-user account from `http://localhost:4300/register`
- Invalid input is caught in the browser before sending
- Taken usernames and emails show a message under the right field
- After success, the sign-in page shows "Account created. Sign in." with the username filled in
- Sign-in remains mock; no other app or API changes
- `ng test` passes; `ng build` succeeds
