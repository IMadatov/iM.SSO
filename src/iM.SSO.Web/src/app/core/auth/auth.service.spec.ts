import { provideHttpClient } from '@angular/common/http'
import { provideHttpClientTesting } from '@angular/common/http/testing'
import { signal } from '@angular/core'
import { TestBed } from '@angular/core/testing'
import { OperatorAuthService } from 'app/api'
import { NavigationService } from 'app/core/navigation/navigation.service'
import { UserService } from 'app/core/user/user.service'
import { User } from 'app/core/user/user.types'
import { DITokens } from 'app/core/utils/di-tokens'
import { of } from 'rxjs'
import { AuthService } from './auth.service'

function b64url(value: object): string {
  return btoa(JSON.stringify(value)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')
}

/** Unsigned JWT whose only meaningful claim is `exp` (seconds from now). */
function jwtWithExp(secondsFromNow: number): string {
  const exp = Math.floor(Date.now() / 1000) + secondsFromNow
  return `${b64url({ alg: 'none', typ: 'JWT' })}.${b64url({ exp })}.sig`
}

describe('AuthService.check', () => {
  const profile: User = { id: '1', email: 'a@b.c', name: 'Admin', permissions: [] }

  let api: jasmine.SpyObj<OperatorAuthService>
  let users: { user: () => User | null; load: jasmine.Spy; reset: jasmine.Spy; set: jasmine.Spy }
  let userState: ReturnType<typeof signal<User | null>>

  beforeEach(() => {
    localStorage.clear()
    sessionStorage.clear()

    api = jasmine.createSpyObj('OperatorAuthService', [
      'signIn',
      'refresh',
      'signInWithToken',
      'forgotPassword',
      'resetPassword',
      'me',
    ])

    userState = signal<User | null>(null)
    users = {
      user: userState.asReadonly(),
      load: jasmine.createSpy('load').and.callFake(() => {
        userState.set(profile)
        return of(profile)
      }),
      reset: jasmine.createSpy('reset').and.callFake(() => userState.set(null)),
      set: jasmine.createSpy('set'),
    }

    TestBed.configureTestingModule({
      providers: [
        AuthService,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: OperatorAuthService, useValue: api },
        { provide: UserService, useValue: users },
        { provide: NavigationService, useValue: { reset: jasmine.createSpy('reset') } },
        { provide: DITokens.API_BASE_URL, useValue: '/api' },
      ],
    })
  })

  afterEach(() => {
    localStorage.clear()
    sessionStorage.clear()
  })

  it('with a valid access token only loads me (no sign-in-with-token)', (done) => {
    localStorage.setItem('accessToken', jwtWithExp(3600))
    localStorage.setItem('refreshToken', 'refresh-1')

    api.signInWithToken.and.returnValue(
      of({ accessToken: jwtWithExp(3600), refreshToken: 'refresh-1', expiresIn: 3600 }),
    )

    const auth = TestBed.inject(AuthService)
    auth.check().subscribe((ok) => {
      expect(ok).toBeTrue()
      expect(api.signInWithToken).not.toHaveBeenCalled()
      expect(users.load).toHaveBeenCalledTimes(1)
      done()
    })
  })
})
