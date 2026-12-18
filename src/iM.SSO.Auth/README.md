# iM.SSO Auth

End-user SSO app for department users. Separate from the admin console (`src/iM.SSO.Web`).

## Status

- `/register` creates an end-user account through `POST /api/end-users/register`.
- `/sign-in` is still a mock: any non-empty username and password "signs in" locally. The end-user sign-in API is a separate slice.
- Not hosted by the Aspire AppHost yet.

## Run

Start the API first (Aspire AppHost, or the API on `http://localhost:5241`). Then:

```bash
npm install
npm start
```

Open `http://localhost:4300/register`.

The development build calls `http://localhost:5241/api` (`src/environments/environment.development.ts`). Production builds call `/api`.

## Test

```bash
CHROME_BIN=/usr/bin/google-chrome npx ng test --watch=false --browsers=ChromeHeadless
```

## Build

```bash
npx ng build
```
