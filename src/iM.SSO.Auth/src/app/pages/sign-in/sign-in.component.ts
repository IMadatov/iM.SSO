import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthSessionService } from '../../core/auth-session.service';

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
  private readonly auth = inject(AuthSessionService);
  private readonly router = inject(Router);

  username = '';
  password = '';
  readonly error = signal('');
  readonly notice = signal('');
  readonly submitting = signal(false);

  constructor() {
    const state = (this.router.currentNavigation()?.extras.state ?? history.state) as
      | RegisteredState
      | null;
    if (state?.registered) {
      this.notice.set('Account created. Sign in.');
      this.username = state.userName ?? '';
      history.replaceState({ ...history.state, registered: undefined, userName: undefined }, '');
    }
  }

  submit(): void {
    if (this.submitting()) {
      return;
    }

    this.error.set('');
    if (!this.username.trim() || !this.password.trim()) {
      this.error.set('Enter your username or email and password.');
      return;
    }

    this.submitting.set(true);
    this.auth
      .signIn(this.username, this.password)
      .pipe(finalize(() => this.submitting.set(false)))
      .subscribe({
        next: () => void this.router.navigateByUrl('/home'),
        error: (err: HttpErrorResponse) =>
          this.error.set(
            err.status === 401
              ? 'Invalid username, email, or password.'
              : 'Sign-in failed. Try again.',
          ),
      });
  }
}
