import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthSessionService, EndUser } from './auth-session.service';

const PAT: EndUser = {
  id: '11111111-1111-1111-1111-111111111111',
  userName: 'pat',
  email: 'pat@example.com',
  displayName: 'Pat',
};

describe('AuthSessionService', () => {
  let service: AuthSessionService;
  let http: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AuthSessionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function expectNothingStored(): void {
    expect(sessionStorage.length).toBe(0);
    expect(localStorage.length).toBe(0);
  }

  it('loads the user from GET /api/end-users/me with credentials', () => {
    let result: EndUser | null | undefined;

    service.loadMe().subscribe((user) => (result = user));

    const request = http.expectOne('/api/end-users/me');
    expect(request.request.method).toBe('GET');
    expect(request.request.withCredentials).toBeTrue();
    request.flush(PAT);

    expect(result).toEqual(PAT);
    expect(service.user()).toEqual(PAT);
    expectNothingStored();
  });

  it('treats 401 from /me as signed out', () => {
    let result: EndUser | null | undefined;

    service.loadMe().subscribe((user) => (result = user));
    http
      .expectOne('/api/end-users/me')
      .flush({ error: 'Not signed in.' }, { status: 401, statusText: 'Unauthorized' });

    expect(result).toBeNull();
    expect(service.user()).toBeNull();
  });

  it('signs in with credentials and keeps the user only in memory', () => {
    let result: EndUser | undefined;

    service.signIn('pat', 'password1').subscribe((user) => (result = user));

    const request = http.expectOne('/api/end-users/sign-in');
    expect(request.request.method).toBe('POST');
    expect(request.request.withCredentials).toBeTrue();
    expect(request.request.body).toEqual({ login: 'pat', password: 'password1' });
    request.flush(PAT);

    expect(result).toEqual(PAT);
    expect(service.user()).toEqual(PAT);
    expectNothingStored();
  });

  it('signs out with credentials and clears the user', () => {
    service.signIn('pat', 'password1').subscribe();
    http.expectOne('/api/end-users/sign-in').flush(PAT);

    service.signOut().subscribe();

    const request = http.expectOne('/api/end-users/sign-out');
    expect(request.request.method).toBe('POST');
    expect(request.request.withCredentials).toBeTrue();
    request.flush({ success: true });

    expect(service.user()).toBeNull();
  });

  it('clears the user even if sign-out fails', () => {
    service.signIn('pat', 'password1').subscribe();
    http.expectOne('/api/end-users/sign-in').flush(PAT);

    service.signOut().subscribe();
    http.expectOne('/api/end-users/sign-out').flush(null, { status: 0, statusText: 'Unknown' });

    expect(service.user()).toBeNull();
  });
});
