import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { Observable } from 'rxjs';
import { authGuard } from './auth.guard';

describe('authGuard', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function activate(): { value?: boolean | UrlTree } {
    const result: { value?: boolean | UrlTree } = {};
    const guard$ = TestBed.runInInjectionContext(
      () =>
        authGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot) as Observable<
          boolean | UrlTree
        >,
    );
    guard$.subscribe((value) => (result.value = value));
    return result;
  }

  it('allows the route when /me returns a user', () => {
    const result = activate();

    http
      .expectOne('/api/end-users/me')
      .flush({ id: '1', userName: 'pat', email: 'pat@example.com', displayName: 'Pat' });

    expect(result.value).toBeTrue();
  });

  it('redirects to sign-in when /me returns 401', () => {
    const result = activate();

    http
      .expectOne('/api/end-users/me')
      .flush({ error: 'Not signed in.' }, { status: 401, statusText: 'Unauthorized' });

    expect(result.value).toEqual(TestBed.inject(Router).parseUrl('/sign-in'));
  });
});
