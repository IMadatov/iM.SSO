import { inject, Injectable, signal } from '@angular/core'
import { MeResponse, OperatorAuthService } from 'app/api'
import { Observable, tap } from 'rxjs'
import { User } from './user.types'

/** Holds the signed-in user. Filled by `AuthService` on sign-in and session restore. */
@Injectable({ providedIn: 'root' })
export class UserService {
  private readonly api = inject(OperatorAuthService)
  private readonly state = signal<User | null>(null)

  /** The current user, or `null` when signed out. */
  readonly user = this.state.asReadonly()

  set(user: User): void {
    this.state.set(user)
  }

  reset(): void {
    this.state.set(null)
  }

  /** `GET auth/me`, then stores the result. */
  load(): Observable<User> {
    return this.api.me().pipe(tap((me) => this.set(toUser(me))))
  }

  /**
   * Profile updates are not exposed by the operator API yet.
   * Kept for Fuse UI hooks; throws until a PATCH endpoint exists.
   */
  update(_patch: Partial<Omit<User, 'id' | 'permissions'>>): Observable<User> {
    throw new Error('PATCH auth/me is not implemented on the operator API')
  }

  /** True when the user has `permission` or the wildcard `'*'`. */
  hasPermission(permission: string): boolean {
    const permissions = this.state()?.permissions ?? []
    return permissions.includes('*') || permissions.includes(permission)
  }
}

function toUser(me: MeResponse): User {
  return {
    id: me.id,
    email: me.email,
    name: me.name,
    permissions: me.permissions ?? [],
  }
}
