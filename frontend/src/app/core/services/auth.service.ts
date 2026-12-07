import { HttpClient } from '@angular/common/http';
import { Service, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { API_BASE_URL } from '../api-config';
import {
  AuthResponseDto,
  AuthUserDto,
  GoogleLoginRequestDto,
  LoginRequestDto,
  RegisterRequestDto,
} from '../models/auth.models';

const AUTH_STORAGE_KEY = 'nutriflow.auth.session';

@Service()
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly authBaseUrl = `${this.apiBaseUrl}/api/v1/auth`;

  private readonly sessionState = signal<AuthResponseDto | null>(this.loadStoredSession());

  readonly currentUser = computed<AuthUserDto | null>(() => this.sessionState()?.user ?? null);
  readonly token = computed<string | null>(() => {
    const session = this.sessionState();
    if (!session || this.isExpired(session.expiresAtUtc)) {
      return null;
    }
    return session.accessToken;
  });
  readonly isAuthenticated = computed<boolean>(() => this.token() !== null);
  readonly isAdmin = computed<boolean>(() => this.currentUser()?.role === 'Admin');

  login(payload: LoginRequestDto): Observable<AuthResponseDto> {
    return this.http
      .post<AuthResponseDto>(`${this.authBaseUrl}/login`, payload)
      .pipe(tap((response) => this.persistSession(response)));
  }

  register(payload: RegisterRequestDto): Observable<AuthResponseDto> {
    return this.http
      .post<AuthResponseDto>(`${this.authBaseUrl}/register`, payload)
      .pipe(tap((response) => this.persistSession(response)));
  }

  googleLogin(idToken: string): Observable<AuthResponseDto> {
    const payload: GoogleLoginRequestDto = { idToken };
    return this.http
      .post<AuthResponseDto>(`${this.authBaseUrl}/google`, payload)
      .pipe(tap((response) => this.persistSession(response)));
  }

  logout(): void {
    this.clearSession();
    void this.router.navigate(['/auth/login']);
  }

  clearSession(): void {
    this.sessionState.set(null);
    try {
      localStorage.removeItem(AUTH_STORAGE_KEY);
    } catch {
      // Ignore storage access errors in restricted browser contexts.
    }
  }

  getValidToken(): string | null {
    const session = this.sessionState();
    if (!session) {
      return null;
    }

    if (this.isExpired(session.expiresAtUtc)) {
      this.clearSession();
      return null;
    }

    return session.accessToken;
  }

  private persistSession(session: AuthResponseDto): void {
    this.sessionState.set(session);
    try {
      localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session));
    } catch {
      // Keep in-memory session even if localStorage is unavailable.
    }
  }

  private loadStoredSession(): AuthResponseDto | null {
    try {
      const raw = localStorage.getItem(AUTH_STORAGE_KEY);
      if (!raw) {
        return null;
      }

      const parsed = JSON.parse(raw) as Partial<AuthResponseDto> | null;
      if (
        !parsed ||
        typeof parsed.accessToken !== 'string' ||
        typeof parsed.expiresAtUtc !== 'string' ||
        !parsed.user ||
        typeof parsed.user.email !== 'string'
      ) {
        localStorage.removeItem(AUTH_STORAGE_KEY);
        return null;
      }

      if (this.isExpired(parsed.expiresAtUtc)) {
        localStorage.removeItem(AUTH_STORAGE_KEY);
        return null;
      }

      return parsed as AuthResponseDto;
    } catch {
      return null;
    }
  }

  private isExpired(expiresAtUtc: string): boolean {
    const expiresAtMs = Date.parse(expiresAtUtc);
    if (Number.isNaN(expiresAtMs)) {
      return true;
    }
    return expiresAtMs <= Date.now();
  }
}
