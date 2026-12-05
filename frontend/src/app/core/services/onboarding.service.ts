import { Service, inject } from '@angular/core';
import { Observable, catchError, map, of } from 'rxjs';
import { UserProfileDto } from '../models/profile.models';
import { ProfileService } from './profile.service';

const ONBOARDING_STORAGE_KEY = 'nutriflow.onboarding.completed';

@Service()
export class OnboardingService {
  private readonly profileService = inject(ProfileService);

  isCompleted(userId: string | null | undefined): boolean {
    if (!userId) {
      return false;
    }

    const mapData = this.readStatusMap();
    return mapData[userId] === true;
  }

  markCompleted(userId: string | null | undefined): void {
    if (!userId) {
      return;
    }

    const mapData = this.readStatusMap();
    mapData[userId] = true;
    this.writeStatusMap(mapData);
  }

  clearForUser(userId: string | null | undefined): void {
    if (!userId) {
      return;
    }

    const mapData = this.readStatusMap();
    if (userId in mapData) {
      delete mapData[userId];
      this.writeStatusMap(mapData);
    }
  }

  hasProfileOnboardingData(profile: UserProfileDto | null | undefined): boolean {
    if (!profile) {
      return false;
    }

    return (
      !profile.isDefaultCalorieTarget ||
      profile.age !== null ||
      profile.gender !== null ||
      profile.heightCm !== null ||
      profile.weightKg !== null ||
      profile.activityLevel !== null ||
      profile.goal !== null ||
      (profile.dietaryRestrictions?.length ?? 0) > 0
    );
  }

  resolvePostGoogleAuthRoute(userId: string, fallbackRoute: string): Observable<string> {
    if (this.isCompleted(userId)) {
      return of(fallbackRoute);
    }

    return this.profileService.loadProfile().pipe(
      map((profile) => {
        if (this.hasProfileOnboardingData(profile)) {
          this.markCompleted(userId);
          return fallbackRoute;
        }
        return '/onboarding';
      }),
      catchError(() => of(fallbackRoute)),
    );
  }

  private readStatusMap(): Record<string, boolean> {
    try {
      const raw = localStorage.getItem(ONBOARDING_STORAGE_KEY);
      if (!raw) {
        return {};
      }
      const parsed = JSON.parse(raw) as unknown;
      if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
        return parsed as Record<string, boolean>;
      }
      return {};
    } catch {
      return {};
    }
  }

  private writeStatusMap(mapData: Record<string, boolean>): void {
    try {
      localStorage.setItem(ONBOARDING_STORAGE_KEY, JSON.stringify(mapData));
    } catch {
      // Ignore storage errors in restricted browser contexts.
    }
  }
}
