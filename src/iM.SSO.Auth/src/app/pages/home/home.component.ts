import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MockAuthService } from '../../core/mock-auth.service';

@Component({
  selector: 'app-home',
  imports: [RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss',
})
export class HomeComponent {
  private readonly auth = inject(MockAuthService);
  private readonly router = inject(Router);

  readonly username = this.auth.username;

  constructor() {
    if (!this.auth.signedIn()) {
      void this.router.navigateByUrl('/sign-in');
    }
  }

  signOut(): void {
    this.auth.signOut();
    void this.router.navigateByUrl('/sign-in');
  }
}
