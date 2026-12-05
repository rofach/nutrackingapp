import { HttpClient } from '@angular/common/http';
import { Service, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { API_BASE_URL } from '../api-config';
import {
  DietaryRestriction,
  UpdateDietaryRestrictionsDto,
  UpdateUserProfileDto,
  UserProfileDto,
} from '../models/profile.models';

@Service()
export class ProfileService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly baseUrl = `${this.apiBaseUrl}/api/v1/profile`;

  private readonly profileState = signal<UserProfileDto | null>(null);

  readonly profile = this.profileState.asReadonly();
  readonly dietaryRestrictions = computed<readonly DietaryRestriction[]>(
    () => this.profileState()?.dietaryRestrictions ?? [],
  );
  readonly dailyCalorieTarget = computed<number>(
    () => this.profileState()?.dailyCalorieTarget ?? 2000,
  );
  readonly macroTargets = computed<{
    proteinGrams: number | null;
    fatGrams: number | null;
    carbsGrams: number | null;
  }>(() => {
    const current = this.profileState();
    return {
      proteinGrams: current?.proteinGrams ?? null,
      fatGrams: current?.fatGrams ?? null,
      carbsGrams: current?.carbsGrams ?? null,
    };
  });

  loadProfile(): Observable<UserProfileDto> {
    return this.http
      .get<UserProfileDto>(this.baseUrl)
      .pipe(tap((profile) => this.profileState.set(profile)));
  }

  updateProfile(dto: UpdateUserProfileDto): Observable<UserProfileDto> {
    return this.http
      .put<UserProfileDto>(this.baseUrl, dto)
      .pipe(tap((profile) => this.profileState.set(profile)));
  }

  updateDietaryRestrictions(dto: UpdateDietaryRestrictionsDto): Observable<UserProfileDto> {
    return this.http
      .put<UserProfileDto>(`${this.baseUrl}/dietary-restrictions`, dto)
      .pipe(tap((profile) => this.profileState.set(profile)));
  }

  clearProfile(): void {
    this.profileState.set(null);
  }
}
