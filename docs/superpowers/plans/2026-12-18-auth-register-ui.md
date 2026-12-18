# Auth UI Register Page Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a real `/register` page to the end-user Auth app (`src/iM.SSO.Auth`) that calls the existing `POST /api/end-users/register`, then sends the person to the mock sign-in page with a success message and their username filled in.

**Architecture:** A hand-written `RegisterApiService` posts to `{environment.apiUrl}/end-users/register` through `HttpClient`. `RegisterComponent` is a standalone component with a reactive form whose validators mirror the API rules on trimmed values. The sign-in page reads router navigation state to show the success message. Card styles move to one shared SCSS file used by both pages.

**Tech Stack:** Angular 20.3 standalone components, signals, `ReactiveFormsModule`, `HttpClient`, Karma + Jasmine (`@angular/build:karma`), ChromeHeadless.

## Global Constraints

- Work only in the worktree `/home/user01/Documents/GitHub/iM.SSO/.worktrees/auth-register-ui` on branch `feat/auth-register-ui`. Never touch the main checkout at `/home/user01/Documents/GitHub/iM.SSO` (another agent is working there).
- Change only `src/iM.SSO.Auth/**` and this repo's `docs/`. No API, AppHost, or `iM.SSO.Web` changes.
- No new npm dependencies. No Orval or generated client.
- Sign-in submit stays mock (`MockAuthService` unchanged).
- API URL: `apiUrl: '/api'` in `environment.ts`; `apiUrl: 'http://localhost:5241/api'` in `environment.development.ts`.
- Request body is exactly `{ userName, email, password, displayName }`. `confirmPassword` is never sent. Values are sent as typed; the API trims.
- Validation runs on trimmed values: username 3–128; email ≤ 256, no spaces, exactly one `@` with text before and after; display name 1–256; password 8–200; confirm equals password (both trimmed).
- Exact UI text:
  - `Username must be 3–128 characters.`
  - `Enter a valid email.`
  - `Display name is required (up to 256 characters).`
  - `Password must be at least 8 characters.`
  - `Passwords do not match.`
  - `This username is already taken.`
  - `This email is already registered.`
  - `Could not create the account. Try again.`
  - `Account created. Sign in.`
  - `Create an account` (link on sign-in to `/register`)
  - `Already have an account?` + `Sign in` (link on register to `/sign-in`)
- `400` shows the API body's `error` string above the submit button.
- After `201`, call `router.navigateByUrl('/sign-in', { state: { registered: true, userName } })`, where `userName` is the response's `userName`.
- Shell setup for every command: `export PATH="$HOME/.nvm/versions/node/v24.15.0/bin:$PATH"` (Node is not on the default PATH).
- Test command (from `src/iM.SSO.Auth` in the worktree): `CHROME_BIN=/usr/bin/google-chrome npx ng test --watch=false --browsers=ChromeHeadless`

Deviation from the spec's file list, decided here: the spec lists `register.component.scss`. Instead, both pages use a shared `src/app/shared/auth-card.scss` (moved from `sign-in.component.scss`), so there is one copy of the card styles.

---

## File Structure

All paths relative to `src/iM.SSO.Auth/`.

| File | Responsibility |
|------|----------------|
| `src/environments/environment.ts` | Production API base URL |
| `src/environments/environment.development.ts` | Dev API base URL |
| `angular.json` | Swap environment file for development builds |
| `src/app/app.config.ts` | Provide `HttpClient` |
| `src/app/core/register-api.service.ts` | Request/response types and `register()` |
| `src/app/core/register-api.service.spec.ts` | Service test |
| `src/app/shared/auth-card.scss` | Card, form, error, notice, and link styles for sign-in and register |
| `src/app/pages/register/register.component.ts` / `.html` | Register form, validators, error handling |
| `src/app/pages/register/register.component.spec.ts` | Register page tests |
| `src/app/app.routes.ts` | `/register` route |
| `src/app/pages/sign-in/sign-in.component.ts` / `.html` | Notice + prefill from navigation state, link to register |
| `src/app/pages/sign-in/sign-in.component.spec.ts` | Sign-in page tests |
| `README.md` | Auth app run and status notes |

---

### Task 1: API plumbing and `RegisterApiService`

**Files:**
- Create: `src/iM.SSO.Auth/src/environments/environment.ts`
- Create: `src/iM.SSO.Auth/src/environments/environment.development.ts`
- Modify: `src/iM.SSO.Auth/angular.json` (build → configurations → development)
- Modify: `src/iM.SSO.Auth/src/app/app.config.ts`
- Create: `src/iM.SSO.Auth/src/app/core/register-api.service.ts`
- Test: `src/iM.SSO.Auth/src/app/core/register-api.service.spec.ts`

**Interfaces:**
- Consumes: nothing
- Produces:
  - `environment.apiUrl: string` from `src/environments/environment.ts`
  - `interface RegisterRequest { userName: string; email: string; password: string; displayName: string }`
  - `interface RegisterResponse { id: string; userName: string; email: string; displayName: string }`
  - `RegisterApiService` (`providedIn: 'root'`) with `register(request: RegisterRequest): Observable<RegisterResponse>`
  - `provideHttpClient()` registered in `appConfig`

- [ ] **Step 1: Install dependencies in the worktree**

```bash
export PATH="$HOME/.nvm/versions/node/v24.15.0/bin:$PATH"
cd /home/user01/Documents/GitHub/iM.SSO/.worktrees/auth-register-ui/src/iM.SSO.Auth
npm ci
```

Expected: completes without errors; `node_modules/` exists.

- [ ] **Step 2: Write the failing service test**

Create `src/app/core/register-api.service.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RegisterApiService, RegisterResponse } from './register-api.service';

describe('RegisterApiService', () => {
  let service: RegisterApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(RegisterApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('posts exactly the four fields to /api/end-users/register', () => {
    const body = {
      userName: 'pat',
      email: 'pat@example.com',
      password: 'password1',
      displayName: 'Pat',
    };
    const created: RegisterResponse = {
      id: '11111111-1111-1111-1111-111111111111',
      userName: 'pat',
      email: 'pat@example.com',
      displayName: 'Pat',
    };
    let result: RegisterResponse | undefined;

    service.register(body).subscribe((response) => (result = response));

    const request = http.expectOne('/api/end-users/register');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush(created, { status: 201, statusText: 'Created' });

    expect(result).toEqual(created);
  });
});
```

- [ ] **Step 3: Run the test to verify it fails**

```bash
CHROME_BIN=/usr/bin/google-chrome npx ng test --watch=false --browsers=ChromeHeadless
```

Expected: FAIL — build error `Could not resolve "./register-api.service"`.

- [ ] **Step 4: Add environment files**

Create `src/environments/environment.ts`:

```ts
export const environment = {
  apiUrl: '/api',
};
```

Create `src/environments/environment.development.ts`:

```ts
export const environment = {
  apiUrl: 'http://localhost:5241/api',
};
```

- [ ] **Step 5: Swap the environment file in development builds**

In `angular.json`, replace the `build.configurations.development` block:

```json
            "development": {
              "optimization": false,
              "extractLicenses": false,
              "sourceMap": true
            }
```

with:

```json
            "development": {
              "optimization": false,
              "extractLicenses": false,
              "sourceMap": true,
              "fileReplacements": [
                {
                  "replace": "src/environments/environment.ts",
                  "with": "src/environments/environment.development.ts"
                }
              ]
            }
```

The `test` target has no replacement, so tests use `apiUrl: '/api'`.

- [ ] **Step 6: Provide `HttpClient`**

Replace `src/app/app.config.ts` with:

```ts
import { provideHttpClient } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners, provideZoneChangeDetection } from '@angular/core';
import { provideRouter } from '@angular/router';

import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes),
    provideHttpClient(),
  ],
};
```

- [ ] **Step 7: Write the service**

Create `src/app/core/register-api.service.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

export interface RegisterRequest {
  userName: string;
  email: string;
  password: string;
  displayName: string;
}

export interface RegisterResponse {
  id: string;
  userName: string;
  email: string;
  displayName: string;
}

@Injectable({ providedIn: 'root' })
export class RegisterApiService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl.replace(/\/+$/, '')}/end-users/register`;

  register(request: RegisterRequest): Observable<RegisterResponse> {
    return this.http.post<RegisterResponse>(this.url, request);
  }
}
```

- [ ] **Step 8: Run tests to verify they pass**

```bash
CHROME_BIN=/usr/bin/google-chrome npx ng test --watch=false --browsers=ChromeHeadless
```

Expected: `TOTAL: 1 SUCCESS`.

- [ ] **Step 9: Verify the development build uses the dev URL**

```bash
npx ng build --configuration development
rg -l "localhost:5241/api" dist/
```

Expected: build succeeds and `rg` prints at least one `dist/` file.

- [ ] **Step 10: Commit**

```bash
cd /home/user01/Documents/GitHub/iM.SSO/.worktrees/auth-register-ui
git add src/iM.SSO.Auth/src/environments src/iM.SSO.Auth/angular.json \
  src/iM.SSO.Auth/src/app/app.config.ts src/iM.SSO.Auth/src/app/core/register-api.service.ts \
  src/iM.SSO.Auth/src/app/core/register-api.service.spec.ts
git commit -m "Add the Auth app API URL and a register API service for end-user registration."
```

---

### Task 2: Register page

**Files:**
- Create: `src/iM.SSO.Auth/src/app/shared/auth-card.scss` (moved from `sign-in.component.scss`, plus new rules)
- Delete: `src/iM.SSO.Auth/src/app/pages/sign-in/sign-in.component.scss`
- Modify: `src/iM.SSO.Auth/src/app/pages/sign-in/sign-in.component.ts` (only `styleUrl`)
- Create: `src/iM.SSO.Auth/src/app/pages/register/register.component.ts`
- Create: `src/iM.SSO.Auth/src/app/pages/register/register.component.html`
- Modify: `src/iM.SSO.Auth/src/app/app.routes.ts`
- Test: `src/iM.SSO.Auth/src/app/pages/register/register.component.spec.ts`

**Interfaces:**
- Consumes: `RegisterApiService.register(request: RegisterRequest): Observable<RegisterResponse>` from Task 1; `provideHttpClient()` in `appConfig`
- Produces:
  - Route `{ path: 'register', component: RegisterComponent }`
  - Navigation on success: `router.navigateByUrl('/sign-in', { state: { registered: true, userName: string } })`
  - Shared stylesheet `src/app/shared/auth-card.scss` with classes `.page`, `.card`, `.eyebrow`, `.lead`, `.error`, `.field-error`, `.notice`, `.switch`
  - DOM hooks used by tests: inputs `input[formControlName="<name>"]`; per-field messages `[data-error="userName" | "email" | "displayName" | "password" | "confirmPassword"]`; form-level message `[data-error="form"]`

- [ ] **Step 1: Write the failing register page tests**

Create `src/app/pages/register/register.component.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RegisterComponent } from './register.component';

const URL = '/api/end-users/register';

const VALID = {
  userName: 'pat',
  email: 'pat@example.com',
  displayName: 'Pat',
  password: 'password1',
  confirmPassword: 'password1',
};

describe('RegisterComponent', () => {
  let fixture: ComponentFixture<RegisterComponent>;
  let http: HttpTestingController;
  let navigateByUrl: jasmine.Spy;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RegisterComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    fixture = TestBed.createComponent(RegisterComponent);
    http = TestBed.inject(HttpTestingController);
    navigateByUrl = spyOn(TestBed.inject(Router), 'navigateByUrl').and.resolveTo(true);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function fill(values: Record<string, string>): void {
    for (const [name, value] of Object.entries(values)) {
      const input = root().querySelector<HTMLInputElement>(`input[formControlName="${name}"]`);
      if (!input) {
        throw new Error(`Missing input ${name}`);
      }
      input.value = value;
      input.dispatchEvent(new Event('input'));
      input.dispatchEvent(new Event('blur'));
    }
    fixture.detectChanges();
  }

  function submit(): void {
    root().querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  function message(key: string): string {
    return root().querySelector(`[data-error="${key}"]`)?.textContent?.trim() ?? '';
  }

  function button(): HTMLButtonElement {
    return root().querySelector<HTMLButtonElement>('button[type="submit"]')!;
  }

  it('shows every field message and sends nothing when the form is empty', () => {
    submit();

    expect(message('userName')).toBe('Username must be 3–128 characters.');
    expect(message('email')).toBe('Enter a valid email.');
    expect(message('displayName')).toBe('Display name is required (up to 256 characters).');
    expect(message('password')).toBe('Password must be at least 8 characters.');
    http.expectNone(URL);
  });

  it('checks rules on trimmed values', () => {
    fill({
      userName: '  ab  ',
      email: 'pat@@example.com',
      displayName: '   ',
      password: '  short  ',
      confirmPassword: '  short  ',
    });
    submit();

    expect(message('userName')).toBe('Username must be 3–128 characters.');
    expect(message('email')).toBe('Enter a valid email.');
    expect(message('displayName')).toBe('Display name is required (up to 256 characters).');
    expect(message('password')).toBe('Password must be at least 8 characters.');
    http.expectNone(URL);
  });

  it('rejects an email with a space', () => {
    fill({ ...VALID, email: 'pat smith@example.com' });
    submit();

    expect(message('email')).toBe('Enter a valid email.');
    http.expectNone(URL);
  });

  it('shows a mismatch message and sends nothing when passwords differ', () => {
    fill({ ...VALID, confirmPassword: 'password2' });
    submit();

    expect(message('confirmPassword')).toBe('Passwords do not match.');
    http.expectNone(URL);
  });

  it('sends the four fields without confirmPassword and navigates to sign-in on 201', () => {
    fill(VALID);
    submit();

    const request = http.expectOne(URL);
    expect(request.request.body).toEqual({
      userName: 'pat',
      email: 'pat@example.com',
      password: 'password1',
      displayName: 'Pat',
    });

    request.flush(
      { id: '1', userName: 'pat', email: 'pat@example.com', displayName: 'Pat' },
      { status: 201, statusText: 'Created' },
    );

    expect(navigateByUrl).toHaveBeenCalledWith('/sign-in', {
      state: { registered: true, userName: 'pat' },
    });
  });

  it('disables the submit button while the request is pending', () => {
    fill(VALID);
    submit();

    expect(button().disabled).toBeTrue();

    http.expectOne(URL).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(button().disabled).toBeFalse();
  });

  it('shows the username message on 409 userName and clears it on edit', () => {
    fill(VALID);
    submit();
    http
      .expectOne(URL)
      .flush(
        { error: 'Username already exists.', field: 'userName' },
        { status: 409, statusText: 'Conflict' },
      );
    fixture.detectChanges();

    expect(message('userName')).toBe('This username is already taken.');

    fill({ userName: 'pat2' });

    expect(message('userName')).toBe('');
  });

  it('shows the email message on 409 email', () => {
    fill(VALID);
    submit();
    http
      .expectOne(URL)
      .flush(
        { error: 'Email already exists.', field: 'email' },
        { status: 409, statusText: 'Conflict' },
      );
    fixture.detectChanges();

    expect(message('email')).toBe('This email is already registered.');
  });

  it('shows the API error text on 400', () => {
    fill(VALID);
    submit();
    http
      .expectOne(URL)
      .flush({ error: 'Invalid registration payload.' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(message('form')).toBe('Invalid registration payload.');
  });

  it('shows the generic message on a server error', () => {
    fill(VALID);
    submit();
    http.expectOne(URL).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(message('form')).toBe('Could not create the account. Try again.');
  });

  it('shows the generic message on a network error', () => {
    fill(VALID);
    submit();
    http.expectOne(URL).error(new ProgressEvent('error'));
    fixture.detectChanges();

    expect(message('form')).toBe('Could not create the account. Try again.');
  });

  it('links back to sign-in', () => {
    const link = root().querySelector<HTMLAnchorElement>('a[href="/sign-in"]');
    expect(link?.textContent?.trim()).toBe('Sign in');
  });
});
```

- [ ] **Step 2: Run the tests to verify they fail**

```bash
CHROME_BIN=/usr/bin/google-chrome npx ng test --watch=false --browsers=ChromeHeadless
```

Expected: FAIL — build error `Could not resolve "./register.component"`.

- [ ] **Step 3: Move card styles to a shared file**

```bash
cd /home/user01/Documents/GitHub/iM.SSO/.worktrees/auth-register-ui/src/iM.SSO.Auth
mkdir -p src/app/shared
git mv src/app/pages/sign-in/sign-in.component.scss src/app/shared/auth-card.scss
```

Append to the end of `src/app/shared/auth-card.scss`:

```scss

button:disabled {
  background: #93c5fd;
  cursor: not-allowed;
}

.field-error {
  margin: -0.5rem 0 0;
  color: #b91c1c;
  font-size: 0.85rem;
}

.notice {
  margin: 0 0 1rem;
  padding: 0.6rem 0.8rem;
  border-radius: 0.55rem;
  background: #dcfce7;
  color: #166534;
  font-size: 0.9rem;
}

.switch {
  margin: 1.25rem 0 0;
  font-size: 0.9rem;
  color: #475569;
}

.switch a {
  color: #1d4ed8;
  font-weight: 600;
}
```

In `src/app/pages/sign-in/sign-in.component.ts`, change:

```ts
  styleUrl: './sign-in.component.scss',
```

to:

```ts
  styleUrl: '../../shared/auth-card.scss',
```

- [ ] **Step 4: Write the register component**

Create `src/app/pages/register/register.component.ts`:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { RegisterApiService } from '../../core/register-api.service';

const GENERIC_ERROR = 'Could not create the account. Try again.';

type FieldName = 'userName' | 'email' | 'displayName' | 'password';

function trimmed(control: AbstractControl): string {
  return String(control.value ?? '').trim();
}

function trimmedLength(min: number, max: number): ValidatorFn {
  return (control) => {
    const length = trimmed(control).length;
    return length >= min && length <= max ? null : { length: true };
  };
}

function looksLikeEmail(control: AbstractControl): ValidationErrors | null {
  const value = trimmed(control);
  const at = value.indexOf('@');
  const valid =
    value.length >= 1 &&
    value.length <= 256 &&
    !value.includes(' ') &&
    at > 0 &&
    at === value.lastIndexOf('@') &&
    at < value.length - 1;
  return valid ? null : { email: true };
}

function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const password = trimmed(group.get('password')!);
  const confirm = trimmed(group.get('confirmPassword')!);
  return password === confirm ? null : { mismatch: true };
}

@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './register.component.html',
  styleUrl: '../../shared/auth-card.scss',
})
export class RegisterComponent {
  private readonly api = inject(RegisterApiService);
  private readonly router = inject(Router);

  readonly submitting = signal(false);
  readonly formError = signal('');

  readonly form = inject(FormBuilder).nonNullable.group(
    {
      userName: ['', trimmedLength(3, 128)],
      email: ['', looksLikeEmail],
      displayName: ['', trimmedLength(1, 256)],
      password: ['', trimmedLength(8, 200)],
      confirmPassword: [''],
    },
    { validators: passwordsMatch },
  );

  showError(name: FieldName): boolean {
    const control = this.form.controls[name];
    return control.invalid && control.touched;
  }

  isTaken(name: 'userName' | 'email'): boolean {
    return this.form.controls[name].hasError('taken');
  }

  showMismatch(): boolean {
    return this.form.hasError('mismatch') && this.form.controls.confirmPassword.touched;
  }

  submit(): void {
    this.formError.set('');
    this.form.markAllAsTouched();
    if (this.form.invalid || this.submitting()) {
      return;
    }

    const { userName, email, password, displayName } = this.form.getRawValue();
    this.submitting.set(true);
    this.api.register({ userName, email, password, displayName }).subscribe({
      next: (created) => {
        this.submitting.set(false);
        void this.router.navigateByUrl('/sign-in', {
          state: { registered: true, userName: created.userName },
        });
      },
      error: (error: HttpErrorResponse) => {
        this.submitting.set(false);
        this.handleError(error);
      },
    });
  }

  private handleError(error: HttpErrorResponse): void {
    const body = error.error as { error?: unknown; field?: unknown } | null;
    const field = body?.field;

    if (error.status === 409 && (field === 'userName' || field === 'email')) {
      this.form.controls[field].setErrors({ taken: true });
      return;
    }

    if (error.status === 400 && typeof body?.error === 'string') {
      this.formError.set(body.error);
      return;
    }

    this.formError.set(GENERIC_ERROR);
  }
}
```

A `taken` error is set with `setErrors`. Angular re-runs the field's validators on the next value change, which replaces `taken`, so the message clears when the user edits the field.

- [ ] **Step 5: Write the register template**

Create `src/app/pages/register/register.component.html`:

```html
<main class="page">
  <section class="card">
    <p class="eyebrow">iM.SSO</p>
    <h1>Create an account</h1>
    <p class="lead">Register once to sign in to department services.</p>

    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <label>
        Username
        <input formControlName="userName" autocomplete="username" />
      </label>
      @if (showError('userName')) {
        <p class="field-error" data-error="userName">
          {{ isTaken('userName') ? 'This username is already taken.' : 'Username must be 3–128 characters.' }}
        </p>
      }

      <label>
        Email
        <input formControlName="email" type="email" autocomplete="email" />
      </label>
      @if (showError('email')) {
        <p class="field-error" data-error="email">
          {{ isTaken('email') ? 'This email is already registered.' : 'Enter a valid email.' }}
        </p>
      }

      <label>
        Display name
        <input formControlName="displayName" autocomplete="name" />
      </label>
      @if (showError('displayName')) {
        <p class="field-error" data-error="displayName">
          Display name is required (up to 256 characters).
        </p>
      }

      <label>
        Password
        <input formControlName="password" type="password" autocomplete="new-password" />
      </label>
      @if (showError('password')) {
        <p class="field-error" data-error="password">Password must be at least 8 characters.</p>
      }

      <label>
        Confirm password
        <input formControlName="confirmPassword" type="password" autocomplete="new-password" />
      </label>
      @if (showMismatch()) {
        <p class="field-error" data-error="confirmPassword">Passwords do not match.</p>
      }

      @if (formError()) {
        <p class="error" role="alert" data-error="form">{{ formError() }}</p>
      }

      <button type="submit" [disabled]="submitting()">
        {{ submitting() ? 'Creating account…' : 'Create account' }}
      </button>
    </form>

    <p class="switch">Already have an account? <a routerLink="/sign-in">Sign in</a></p>
  </section>
</main>
```

- [ ] **Step 6: Add the route**

Replace `src/app/app.routes.ts` with:

```ts
import { Routes } from '@angular/router';
import { HomeComponent } from './pages/home/home.component';
import { RegisterComponent } from './pages/register/register.component';
import { SignInComponent } from './pages/sign-in/sign-in.component';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'sign-in' },
  { path: 'sign-in', component: SignInComponent },
  { path: 'register', component: RegisterComponent },
  { path: 'home', component: HomeComponent },
  { path: '**', redirectTo: 'sign-in' },
];
```

- [ ] **Step 7: Run tests to verify they pass**

```bash
CHROME_BIN=/usr/bin/google-chrome npx ng test --watch=false --browsers=ChromeHeadless
```

Expected: `TOTAL: 13 SUCCESS` (1 service + 12 register).

- [ ] **Step 8: Verify the production build**

```bash
npx ng build
```

Expected: build succeeds with no budget errors.

- [ ] **Step 9: Commit**

```bash
cd /home/user01/Documents/GitHub/iM.SSO/.worktrees/auth-register-ui
git add -A src/iM.SSO.Auth/src/app
git commit -m "Add the Auth register page that validates input and calls the end-user register API."
```

---

### Task 3: Sign-in link, success notice, and README

**Files:**
- Modify: `src/iM.SSO.Auth/src/app/pages/sign-in/sign-in.component.ts`
- Modify: `src/iM.SSO.Auth/src/app/pages/sign-in/sign-in.component.html`
- Modify: `src/iM.SSO.Auth/README.md`
- Test: `src/iM.SSO.Auth/src/app/pages/sign-in/sign-in.component.spec.ts`

**Interfaces:**
- Consumes: navigation state `{ registered: true, userName: string }` from Task 2; `/register` route from Task 2; shared `auth-card.scss` classes `.notice` and `.switch`
- Produces: `SignInComponent.notice: Signal<string>`; DOM hook `[data-notice]`

- [ ] **Step 1: Write the failing sign-in tests**

Create `src/app/pages/sign-in/sign-in.component.spec.ts`:

```ts
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SignInComponent } from './sign-in.component';

describe('SignInComponent', () => {
  afterEach(() => history.replaceState(null, ''));

  async function create(): Promise<ComponentFixture<SignInComponent>> {
    await TestBed.configureTestingModule({
      imports: [SignInComponent],
      providers: [provideRouter([])],
    }).compileComponents();

    const fixture = TestBed.createComponent(SignInComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  function root(fixture: ComponentFixture<SignInComponent>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the notice and fills the username after registering', async () => {
    history.replaceState({ registered: true, userName: 'pat' }, '');

    const fixture = await create();

    expect(root(fixture).querySelector('[data-notice]')?.textContent?.trim()).toBe(
      'Account created. Sign in.',
    );
    expect(root(fixture).querySelector<HTMLInputElement>('input[name="username"]')!.value).toBe(
      'pat',
    );
  });

  it('shows no notice without registration state', async () => {
    const fixture = await create();

    expect(root(fixture).querySelector('[data-notice]')).toBeNull();
    expect(root(fixture).querySelector<HTMLInputElement>('input[name="username"]')!.value).toBe('');
  });

  it('links to the register page', async () => {
    const fixture = await create();

    const link = root(fixture).querySelector<HTMLAnchorElement>('a[href="/register"]');
    expect(link?.textContent?.trim()).toBe('Create an account');
  });
});
```

- [ ] **Step 2: Run the tests to verify they fail**

```bash
CHROME_BIN=/usr/bin/google-chrome npx ng test --watch=false --browsers=ChromeHeadless
```

Expected: FAIL — the three new `SignInComponent` tests fail (no `[data-notice]`, empty username, no `/register` link). The 13 earlier tests still pass.

- [ ] **Step 3: Read navigation state in the sign-in component**

Replace `src/app/pages/sign-in/sign-in.component.ts` with:

```ts
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MockAuthService } from '../../core/mock-auth.service';

interface RegisteredState {
  registered?: boolean;
  userName?: string;
}

@Component({
  selector: 'app-sign-in',
  imports: [FormsModule, RouterLink],
  templateUrl: './sign-in.component.html',
  styleUrl: '../../shared/auth-card.scss',
})
export class SignInComponent {
  private readonly auth = inject(MockAuthService);
  private readonly router = inject(Router);

  username = '';
  password = '';
  readonly error = signal('');
  readonly notice = signal('');

  constructor() {
    const state = (this.router.currentNavigation()?.extras.state ?? history.state) as
      | RegisteredState
      | null;
    if (state?.registered) {
      this.notice.set('Account created. Sign in.');
      this.username = state.userName ?? '';
    }
  }

  submit(): void {
    this.error.set('');
    if (!this.auth.signIn(this.username, this.password)) {
      this.error.set('Enter a username and password (mock accepts any non-empty values).');
      return;
    }

    void this.router.navigateByUrl('/home');
  }
}
```

`currentNavigation()` holds the state while the router is still activating the page; `history.state` covers the case where navigation has already finished.

- [ ] **Step 4: Add the notice and link to the template**

Replace `src/app/pages/sign-in/sign-in.component.html` with:

```html
<main class="page">
  <section class="card">
    <p class="eyebrow">iM.SSO</p>
    <h1>Sign in</h1>
    <p class="lead">End-user SSO (mock). Not wired to the API yet.</p>

    @if (notice()) {
      <p class="notice" role="status" data-notice>{{ notice() }}</p>
    }

    <form (ngSubmit)="submit()">
      <label>
        Username
        <input name="username" [(ngModel)]="username" autocomplete="username" required />
      </label>
      <label>
        Password
        <input
          name="password"
          type="password"
          [(ngModel)]="password"
          autocomplete="current-password"
          required
        />
      </label>

      @if (error()) {
        <p class="error" role="alert">{{ error() }}</p>
      }

      <button type="submit">Sign in</button>
    </form>

    <p class="switch">New here? <a routerLink="/register">Create an account</a></p>
  </section>
</main>
```

- [ ] **Step 5: Run tests to verify they pass**

```bash
CHROME_BIN=/usr/bin/google-chrome npx ng test --watch=false --browsers=ChromeHeadless
```

Expected: `TOTAL: 16 SUCCESS`.

- [ ] **Step 6: Update the Auth README**

Replace `src/iM.SSO.Auth/README.md` with:

````markdown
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
````

- [ ] **Step 7: Verify the production build**

```bash
npx ng build
```

Expected: build succeeds.

- [ ] **Step 8: Commit**

```bash
cd /home/user01/Documents/GitHub/iM.SSO/.worktrees/auth-register-ui
git add src/iM.SSO.Auth/src/app/pages/sign-in src/iM.SSO.Auth/README.md
git commit -m "Link sign-in and register, and show a success notice with the username after registering."
```

- [ ] **Step 9: Manual browser check**

1. Check whether the API is up: `curl -s -o /dev/null -w '%{http_code}\n' http://localhost:5241/openapi/v1.json` → `200`. If not, start the Aspire AppHost: `dotnet run --project src/iM.SSO.AppHost` from the main repo root, and wait for `api` to be healthy.
2. Start the Auth app from the worktree on a free port (4300 may already be used by the main checkout): `PORT=4301 npm start` in `.worktrees/auth-register-ui/src/iM.SSO.Auth`.
3. Open `http://localhost:4301/register`. Submit empty → four field messages. Register a new username/email.
4. Expect the sign-in page with "Account created. Sign in." and the username filled in.
5. Register the same username again → "This username is already taken." under Username.

Expected: all five behave as described. No commit for this step.
