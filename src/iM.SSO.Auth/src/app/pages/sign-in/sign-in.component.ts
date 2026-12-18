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
      history.replaceState({ ...history.state, registered: undefined, userName: undefined }, '');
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
