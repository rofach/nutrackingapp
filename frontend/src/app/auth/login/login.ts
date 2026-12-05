import { NgOptimizedImage } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize, switchMap } from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { AuthService } from '../../core/services/auth.service';
import { OnboardingService } from '../../core/services/onboarding.service';
import { GoogleSignInButton } from '../google-signin-button/google-signin-button';

@Component({
  selector: 'app-login',
  imports: [
    GoogleSignInButton,
    MatIconModule,
    MatProgressSpinnerModule,
    NgOptimizedImage,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './login.html',
  styleUrl: '../auth.scss',
})
export class Login {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly onboardingService = inject(OnboardingService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly isSubmitting = signal(false);
  protected readonly showPassword = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required]],
  });

  protected togglePasswordVisibility(): void {
    this.showPassword.update((visible) => !visible);
  }

  protected onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.errorMessage.set(null);
    this.isSubmitting.set(true);

    const { email, password } = this.form.getRawValue();
    this.authService
      .login({ email: email.trim(), password })
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: () => this.navigateAfterAuth(),
        error: (err: unknown) => {
          const apiError = extractApiError(err);
          this.errorMessage.set(apiError.message);
        },
      });
  }

  protected onGoogleCredential(idToken: string): void {
    this.errorMessage.set(null);
    this.isSubmitting.set(true);

    const fallbackTarget = this.getPostAuthTarget();

    this.authService
      .googleLogin(idToken)
      .pipe(
        switchMap((response) =>
          this.onboardingService.resolvePostGoogleAuthRoute(response.user.id, fallbackTarget),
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

  private navigateAfterAuth(): void {
    void this.router.navigateByUrl(this.getPostAuthTarget());
  }

  private getPostAuthTarget(): string {
    const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
    return returnUrl && returnUrl.startsWith('/') && !returnUrl.startsWith('/auth/')
      ? returnUrl
      : '/products';
  }
}
