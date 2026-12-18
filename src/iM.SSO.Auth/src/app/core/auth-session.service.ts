import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, catchError, finalize, map, of, tap } from 'rxjs';
import { environment } from '../../environments/environment';

export interface EndUser {
  id: string;
  userName: string;
  email: string;
  displayName: string;
}

/**
 * The HttpOnly imsso_session cookie is the only session state; the user is held in memory
 * and re-read from /me, never written to browser storage.
 */
@Injectable({ providedIn: 'root' })
export class AuthSessionService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl.replace(/\/+$/, '')}/end-users`;
  private readonly options = { withCredentials: true };

  readonly user = signal<EndUser | null>(null);

  loadMe(): Observable<EndUser | null> {
    return this.http.get<EndUser>(`${this.baseUrl}/me`, this.options).pipe(
      catchError(() => of(null)),
      tap((user) => this.user.set(user)),
    );
  }

  signIn(login: string, password: string): Observable<EndUser> {
    return this.http
      .post<EndUser>(`${this.baseUrl}/sign-in`, { login, password }, this.options)
      .pipe(tap((user) => this.user.set(user)));
  }

  signOut(): Observable<void> {
    return this.http.post(`${this.baseUrl}/sign-out`, null, this.options).pipe(
      map(() => undefined),
      catchError(() => of(undefined)),
      finalize(() => this.user.set(null)),
    );
  }
}
