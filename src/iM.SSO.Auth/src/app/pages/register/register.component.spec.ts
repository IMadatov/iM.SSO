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

  it('sends padded field values as typed when validation passes on trimmed values', () => {
    fill({
      userName: '  pat  ',
      email: 'pat@example.com',
      displayName: '  Pat  ',
      password: '  password1  ',
      confirmPassword: 'password1',
    });
    submit();

    const request = http.expectOne(URL);
    expect(request.request.body).toEqual({
      userName: '  pat  ',
      email: 'pat@example.com',
      password: '  password1  ',
      displayName: '  Pat  ',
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
