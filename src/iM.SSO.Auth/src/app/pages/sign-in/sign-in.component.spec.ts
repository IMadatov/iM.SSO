import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { SignInComponent } from './sign-in.component';

describe('SignInComponent', () => {
  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    history.replaceState(null, '');
  });

  async function create(): Promise<ComponentFixture<SignInComponent>> {
    await TestBed.configureTestingModule({
      imports: [SignInComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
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

  it('clears registration keys from history state while preserving other keys', async () => {
    history.replaceState({ registered: true, userName: 'pat', navigationId: 1 }, '');

    await create();

    expect(history.state.registered).toBeUndefined();
    expect(history.state.userName).toBeUndefined();
    expect(history.state.navigationId).toBe(1);
  });

  it('shows no notice without registration state', async () => {
    const fixture = await create();

    expect(root(fixture).querySelector('[data-notice]')).toBeNull();
    expect(root(fixture).querySelector<HTMLInputElement>('input[name="username"]')!.value).toBe('');
  });

  async function submitWith(
    fixture: ComponentFixture<SignInComponent>,
    username: string,
    password: string,
  ): Promise<void> {
    for (const [name, value] of [
      ['username', username],
      ['password', password],
    ]) {
      const input = root(fixture).querySelector<HTMLInputElement>(`input[name="${name}"]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    root(fixture).querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    await fixture.whenStable();
  }

  it('signs in through the API and navigates home without touching browser storage', async () => {
    sessionStorage.clear();
    localStorage.clear();
    const fixture = await create();
    const navigateByUrl = spyOn(TestBed.inject(Router), 'navigateByUrl').and.resolveTo(true);

    await submitWith(fixture, 'pat', 'password1');
    const request = TestBed.inject(HttpTestingController).expectOne('/api/end-users/sign-in');
    expect(request.request.body).toEqual({ login: 'pat', password: 'password1' });
    request.flush({ id: '1', userName: 'pat', email: 'pat@example.com', displayName: 'Pat' });

    expect(navigateByUrl).toHaveBeenCalledWith('/home');
    expect(sessionStorage.length).toBe(0);
    expect(localStorage.length).toBe(0);
  });

  it('shows a generic error on 401 and stays on the page', async () => {
    const fixture = await create();
    const navigateByUrl = spyOn(TestBed.inject(Router), 'navigateByUrl').and.resolveTo(true);

    await submitWith(fixture, 'pat', 'wrong');
    TestBed.inject(HttpTestingController)
      .expectOne('/api/end-users/sign-in')
      .flush({ error: 'Invalid credentials.' }, { status: 401, statusText: 'Unauthorized' });
    fixture.detectChanges();

    expect(root(fixture).querySelector('[role="alert"]')?.textContent?.trim()).toBe(
      'Invalid username, email, or password.',
    );
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  it('does not call the API with empty fields', async () => {
    const fixture = await create();

    await submitWith(fixture, '  ', '');
    fixture.detectChanges();

    TestBed.inject(HttpTestingController).expectNone('/api/end-users/sign-in');
    expect(root(fixture).querySelector('[role="alert"]')?.textContent?.trim()).toBe(
      'Enter your username or email and password.',
    );
  });

  it('links to the register page', async () => {
    const fixture = await create();

    const link = root(fixture).querySelector<HTMLAnchorElement>('a[href="/register"]');
    expect(link?.textContent?.trim()).toBe('Create an account');
  });
});
