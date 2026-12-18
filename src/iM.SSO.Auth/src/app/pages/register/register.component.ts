import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { RegisterApiService } from '../../core/register-api.service';

const GENERIC_ERROR = 'Could not create the account. Try again.';

type FieldName = 'userName' | 'email' | 'displayName' | 'password';

function trimmed(control: AbstractControl): string {
  return String(control.value ?? '').trim();
}

function trimmedLength(min: number, max: number): ValidatorFn {
  return (control) => {
    const length = trimmed(control).length;
    return length >= min && length <= max ? null : { length: true };
  };
}

function looksLikeEmail(control: AbstractControl): ValidationErrors | null {
  const value = trimmed(control);
  const at = value.indexOf('@');
  const valid =
    value.length >= 1 &&
    value.length <= 256 &&
    !value.includes(' ') &&
    at > 0 &&
    at === value.lastIndexOf('@') &&
    at < value.length - 1;
  return valid ? null : { email: true };
}

function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const password = trimmed(group.get('password')!);
  const confirm = trimmed(group.get('confirmPassword')!);
  return password === confirm ? null : { mismatch: true };
}

@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './register.component.html',
  styleUrl: '../../shared/auth-card.scss',
})
export class RegisterComponent {
  private readonly api = inject(RegisterApiService);
  private readonly router = inject(Router);

  readonly submitting = signal(false);
  readonly formError = signal('');

  readonly form = inject(FormBuilder).nonNullable.group(
    {
      userName: ['', trimmedLength(3, 128)],
      email: ['', looksLikeEmail],
      displayName: ['', trimmedLength(1, 256)],
      password: ['', trimmedLength(8, 200)],
      confirmPassword: [''],
    },
    { validators: passwordsMatch },
  );

  showError(name: FieldName): boolean {
    const control = this.form.controls[name];
    return control.invalid && control.touched;
  }

  isTaken(name: 'userName' | 'email'): boolean {
    return this.form.controls[name].hasError('taken');
  }

  showMismatch(): boolean {
    return this.form.hasError('mismatch') && this.form.controls.confirmPassword.touched;
  }

  submit(): void {
    this.formError.set('');
    this.form.markAllAsTouched();
    if (this.form.invalid || this.submitting()) {
      return;
    }

    const { userName, email, password, displayName } = this.form.getRawValue();
    this.submitting.set(true);
    this.api.register({ userName, email, password, displayName }).subscribe({
      next: (created) => {
        this.submitting.set(false);
        void this.router.navigateByUrl('/sign-in', {
          state: { registered: true, userName: created.userName },
        });
      },
      error: (error: HttpErrorResponse) => {
        this.submitting.set(false);
        this.handleError(error);
      },
    });
  }

  private handleError(error: HttpErrorResponse): void {
    const body = error.error as { error?: unknown; field?: unknown } | null;
    const field = body?.field;

    if (error.status === 409 && (field === 'userName' || field === 'email')) {
      this.form.controls[field].setErrors({ taken: true });
      return;
    }

    if (error.status === 400 && typeof body?.error === 'string') {
      this.formError.set(body.error);
      return;
    }

    this.formError.set(GENERIC_ERROR);
  }
}
