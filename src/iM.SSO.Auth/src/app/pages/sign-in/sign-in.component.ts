import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MockAuthService } from '../../core/mock-auth.service';

@Component({
  selector: 'app-sign-in',
  imports: [FormsModule],
  templateUrl: './sign-in.component.html',
  styleUrl: '../../shared/auth-card.scss',
})
export class SignInComponent {
  private readonly auth = inject(MockAuthService);
  private readonly router = inject(Router);

  username = '';
  password = '';
  readonly error = signal('');

  submit(): void {
    this.error.set('');
    if (!this.auth.signIn(this.username, this.password)) {
      this.error.set('Enter a username and password (mock accepts any non-empty values).');
      return;
    }

    void this.router.navigateByUrl('/home');
  }
}
