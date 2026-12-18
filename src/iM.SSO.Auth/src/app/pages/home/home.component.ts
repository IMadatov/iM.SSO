import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AuthSessionService } from '../../core/auth-session.service';

@Component({
  selector: 'app-home',
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss',
})
export class HomeComponent {
  private readonly auth = inject(AuthSessionService);
  private readonly router = inject(Router);

  readonly user = this.auth.user;

  signOut(): void {
    this.auth.signOut().subscribe(() => void this.router.navigateByUrl('/sign-in'));
  }
}
