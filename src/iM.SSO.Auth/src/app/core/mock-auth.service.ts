import { Injectable, signal } from '@angular/core';

const STORAGE_KEY = 'im-sso-auth.mockSignedIn';
const USER_KEY = 'im-sso-auth.mockUsername';

@Injectable({ providedIn: 'root' })
export class MockAuthService {
  readonly signedIn = signal(this.readSignedIn());
  readonly username = signal(sessionStorage.getItem(USER_KEY) ?? '');

  signIn(username: string, password: string): boolean {
    const user = username.trim();
    if (!user || !password.trim()) {
      return false;
    }

    sessionStorage.setItem(STORAGE_KEY, '1');
    sessionStorage.setItem(USER_KEY, user);
    this.signedIn.set(true);
    this.username.set(user);
    return true;
  }

  signOut(): void {
    sessionStorage.removeItem(STORAGE_KEY);
    sessionStorage.removeItem(USER_KEY);
    this.signedIn.set(false);
    this.username.set('');
  }

  private readSignedIn(): boolean {
    return sessionStorage.getItem(STORAGE_KEY) === '1';
  }
}
