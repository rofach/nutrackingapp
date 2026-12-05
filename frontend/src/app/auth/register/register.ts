import { NgOptimizedImage } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Router, RouterLink } from '@angular/router';
import { finalize, switchMap } from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { AuthService } from '../../core/services/auth.service';
import { OnboardingService } from '../../core/services/onboarding.service';
import { GoogleSignInButton } from '../google-signin-button/google-signin-button';

const passwordComplexityValidator: ValidatorFn = (
  control: AbstractControl,
): ValidationErrors | null => {
  const value = String(control.value ?? '');
  if (!value) {
    return null;
  }

  const errors: ValidationErrors = {};
  if (!/[A-Z]/.test(value)) {
    errors['missingUppercase'] = true;
  }
  if (!/[a-z]/.test(value)) {
    errors['missingLowercase'] = true;
  }
  if (!/[0-9]/.test(value)) {
    errors['missingDigit'] = true;
  }

  return Object.keys(errors).length > 0 ? errors : null;
};

const passwordsMatchValidator: ValidatorFn = (
  group: AbstractControl,
): ValidationErrors | null => {
  const password = group.get('password')?.value;
  const confirmPassword = group.get('confirmPassword')?.value;
  if (!confirmPassword) {
    return null;
  }
  return password === confirmPassword ? null : { passwordMismatch: true };
};

@Component({
  selector: 'app-register',
  imports: [
    GoogleSignInButton,
    MatIconModule,
    MatProgressSpinnerModule,
    NgOptimizedImage,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './register.html',
  styleUrl: '../auth.scss',
})
export class Register {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly onboardingService = inject(OnboardingService);
  private readonly router = inject(Router);

  protected readonly isSubmitting = signal(false);
  protected readonly showPassword = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group(
    {
      displayName: ['', [Validators.maxLength(100)]],
      email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
      password: [
        '',
        [
          Validators.required,
          Validators.minLength(8),
          Validators.maxLength(128),
          passwordComplexityValidator,
        ],
      ],
      confirmPassword: ['', [Validators.required]],
    },
    { validators: [passwordsMatchValidator] },
  );

  protected togglePasswordVisibility(): void {
    this.showPassword.update((visible) => !visible);
  }

  protected hasMinLength(): boolean {
    return this.form.controls.password.value.length >= 8;
  }

  protected hasUppercase(): boolean {
    return /[A-Z]/.test(this.form.controls.password.value);
  }

  protected hasLowercase(): boolean {
    return /[a-z]/.test(this.form.controls.password.value);
  }

  protected hasDigit(): boolean {
    return /[0-9]/.test(this.form.controls.password.value);
  }

  protected onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.errorMessage.set(null);
    this.isSubmitting.set(true);

    const { displayName, email, password } = this.form.getRawValue();
    const trimmedName = displayName.trim();

    this.authService
      .register({
        email: email.trim(),
        password,
        displayName: trimmedName.length > 0 ? trimmedName : null,
      })
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: (response) => {
          this.onboardingService.clearForUser(response.user.id);
          void this.router.navigate(['/onboarding']);
        },
        error: (err: unknown) => {
          const apiError = extractApiError(err);
          this.errorMessage.set(apiError.message);
        },
      });
  }

  protected onGoogleCredential(idToken: string): void {
    this.errorMessage.set(null);
    this.isSubmitting.set(true);

    this.authService
      .googleLogin(idToken)
      .pipe(
        switchMap((response) =>
          this.onboardingService.resolvePostGoogleAuthRoute(response.user.id, '/products'),
        ),
        finalize(() => this.isSubmitting.set(false)),
      )
      .subscribe({
        next: (targetRoute) => {
          void this.router.navigateByUrl(targetRoute);
        },
        error: (err: unknown) => {
          const apiError = extractApiError(err);
          this.errorMessage.set(apiError.message);
        },
      });
  }
}
