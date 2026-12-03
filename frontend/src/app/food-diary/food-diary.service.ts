import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Service, effect, inject, signal, untracked } from '@angular/core';
import { Observable, catchError, of, tap, throwError } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import { AuthService } from '../core/services/auth.service';
import {
  CalorieLimitStatusDto,
  CreateFoodDiaryEntryDto,
  DuplicateMealDto,
  EvaluateCalorieLimitDto,
  FoodDiaryEntryResponseDto,
  UpdateFoodDiaryEntryDto,
} from './food-diary.models';

const STORAGE_KEY_PREFIX = 'nutriflow.food-diary.';

@Service()
export class FoodDiaryService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly authService = inject(AuthService);

  private readonly diaryBaseUrl = `${this.apiBaseUrl}/api/v1/food-diary`;
  private readonly calorieLimitUrl = `${this.apiBaseUrl}/api/v1/nutrition-goals/calorie-limit/evaluate`;

  private loadedUserId = this.resolveCurrentUserId();
  private readonly entriesSignal = signal<FoodDiaryEntryResponseDto[]>(
    this.loadFromStorage(this.loadedUserId),
  );

  readonly entries = this.entriesSignal.asReadonly();

  constructor() {
    effect(() => {
      const activeUserId = this.authService.currentUser()?.id ?? 'anon';
      untracked(() => {
        if (activeUserId !== this.loadedUserId) {
          this.loadedUserId = activeUserId;
          this.entriesSignal.set(this.loadFromStorage(activeUserId));
        }
      });
    });
  }

  syncWithCurrentUser(): void {
    const activeUserId = this.resolveCurrentUserId();
    if (activeUserId !== this.loadedUserId) {
      this.loadedUserId = activeUserId;
      this.entriesSignal.set(this.loadFromStorage(activeUserId));
    }
  }

  createEntry(dto: CreateFoodDiaryEntryDto): Observable<FoodDiaryEntryResponseDto> {
    return this.http
      .post<FoodDiaryEntryResponseDto>(`${this.diaryBaseUrl}/entries`, dto)
      .pipe(tap((created) => this.upsertEntriesInStore([created])));
  }

  updateEntry(id: string, dto: UpdateFoodDiaryEntryDto): Observable<FoodDiaryEntryResponseDto> {
    return this.http
      .put<FoodDiaryEntryResponseDto>(`${this.diaryBaseUrl}/entries/${id}`, dto)
      .pipe(tap((updated) => this.replaceEntryInStore(updated)));
  }

  deleteEntry(id: string): Observable<void> {
    return this.http.delete<void>(`${this.diaryBaseUrl}/entries/${id}`).pipe(
      tap(() => this.removeEntryLocally(id)),
      catchError((error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 404) {
          this.removeEntryLocally(id);
          return of(undefined);
        }
        return throwError(() => error);
      }),
    );
  }

  duplicateMeal(dto: DuplicateMealDto): Observable<FoodDiaryEntryResponseDto[]> {
    return this.http
      .post<FoodDiaryEntryResponseDto[]>(`${this.diaryBaseUrl}/meals/duplicate`, dto)
      .pipe(tap((duplicated) => this.upsertEntriesInStore(duplicated)));
  }

  evaluateCalorieLimit(dto: EvaluateCalorieLimitDto): Observable<CalorieLimitStatusDto> {
    return this.http.post<CalorieLimitStatusDto>(this.calorieLimitUrl, dto);
  }

  entriesForDate(date: string): FoodDiaryEntryResponseDto[] {
    return this.entriesSignal().filter((entry) => entry.date === date);
  }

  replaceEntryInStore(updated: FoodDiaryEntryResponseDto): void {
    this.syncWithCurrentUser();
    this.entriesSignal.update((current) => {
      const exists = current.some((item) => item.id === updated.id);
      const next = exists
        ? current.map((item) => (item.id === updated.id ? updated : item))
        : [...current, updated];
      this.persistToStorage(this.loadedUserId, next);
      return next;
    });
  }

  upsertEntriesInStore(incoming: readonly FoodDiaryEntryResponseDto[]): void {
    if (incoming.length === 0) {
      return;
    }

    this.syncWithCurrentUser();
    this.entriesSignal.update((current) => {
      const byId = new Map(current.map((item) => [item.id, item] as const));
      for (const entry of incoming) {
        byId.set(entry.id, entry);
      }
      const next = Array.from(byId.values());
      this.persistToStorage(this.loadedUserId, next);
      return next;
    });
  }

  removeEntryLocally(id: string): void {
    this.syncWithCurrentUser();
    this.entriesSignal.update((current) => {
      const next = current.filter((item) => item.id !== id);
      if (next.length !== current.length) {
        this.persistToStorage(this.loadedUserId, next);
      }
      return next;
    });
  }

  private resolveCurrentUserId(): string {
    return this.authService.currentUser()?.id ?? 'anon';
  }

  private storageKey(userId: string): string {
    return `${STORAGE_KEY_PREFIX}${userId}`;
  }

  private loadFromStorage(userId: string): FoodDiaryEntryResponseDto[] {
    try {
      const raw = localStorage.getItem(this.storageKey(userId));
      if (!raw) {
        return [];
      }

      const parsed: unknown = JSON.parse(raw);
      if (!Array.isArray(parsed)) {
        return [];
      }

      return parsed.filter(isValidDiaryEntry);
    } catch {
      return [];
    }
  }

  private persistToStorage(userId: string, entries: readonly FoodDiaryEntryResponseDto[]): void {
    try {
      localStorage.setItem(this.storageKey(userId), JSON.stringify(entries));
    } catch {
      // Keep in-memory state if localStorage is unavailable or quota-exceeded.
    }
  }
}

function isValidDiaryEntry(value: unknown): value is FoodDiaryEntryResponseDto {
  if (typeof value !== 'object' || value === null) {
    return false;
  }

  const record = value as Record<string, unknown>;
  return (
    typeof record['id'] === 'string' &&
    typeof record['productId'] === 'string' &&
    typeof record['productName'] === 'string' &&
    typeof record['date'] === 'string' &&
    typeof record['mealType'] === 'string' &&
    typeof record['weightGrams'] === 'number' &&
    typeof record['calories'] === 'number' &&
    typeof record['proteinGrams'] === 'number' &&
    typeof record['fatGrams'] === 'number' &&
    typeof record['carbsGrams'] === 'number'
  );
}
