import { DecimalPipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { Subject, catchError, distinctUntilChanged, of, switchMap, tap } from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { MEAL_TYPE_LABELS, MealType } from '../../core/models/profile.models';
import { NotificationService } from '../../core/services/notification.service';
import { ProfileService } from '../../core/services/profile.service';
import { CalorieLimitCard } from '../calorie-limit-card/calorie-limit-card';
import { DiaryEntryModal, DiaryEntryModalData } from '../diary-entry-modal/diary-entry-modal';
import {
  DuplicateMealModal,
  DuplicateMealModalData,
  DuplicateMealModalResult,
} from '../duplicate-meal-modal/duplicate-meal-modal';
import {
  CalorieLimitStatusDto,
  EvaluateCalorieLimitDto,
  FoodDiaryEntryResponseDto,
  MEAL_TYPE_ICONS,
  MEAL_TYPE_ORDER,
} from '../food-diary.models';
import { FoodDiaryService } from '../food-diary.service';

interface MacroTotals {
  calories: number;
  proteinGrams: number;
  fatGrams: number;
  carbsGrams: number;
}

interface MealGroupViewModel {
  mealType: MealType;
  label: string;
  icon: string;
  entries: FoodDiaryEntryResponseDto[];
  totals: MacroTotals;
}

function formatLocalIsoDate(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

function shiftLocalIsoDate(isoDate: string, deltaDays: number): string {
  const parts = isoDate.split('-').map(Number);
  const year = parts[0];
  const month = parts[1];
  const day = parts[2];
  if (!year || !month || !day) {
    return formatLocalIsoDate(new Date());
  }
  const shifted = new Date(year, month - 1, day + deltaDays);
  return formatLocalIsoDate(shifted);
}

function roundOne(value: number): number {
  return Math.round(value * 10) / 10;
}

function formatCopiedEntriesToast(count: number): string {
  const absMod100 = Math.abs(count) % 100;
  const absMod10 = absMod100 % 10;
  if (absMod100 >= 11 && absMod100 <= 14) {
    return `Скопійовано ${count} записів`;
  }
  if (absMod10 === 1) {
    return `Скопійовано ${count} запис`;
  }
  if (absMod10 >= 2 && absMod10 <= 4) {
    return `Скопійовано ${count} записи`;
  }
  return `Скопійовано ${count} записів`;
}

function sumNutrition(entries: readonly FoodDiaryEntryResponseDto[]): MacroTotals {
  let calories = 0;
  let proteinGrams = 0;
  let fatGrams = 0;
  let carbsGrams = 0;

  for (const entry of entries) {
    calories += entry.calories;
    proteinGrams += entry.proteinGrams;
    fatGrams += entry.fatGrams;
    carbsGrams += entry.carbsGrams;
  }

  return {
    calories: roundOne(calories),
    proteinGrams: roundOne(proteinGrams),
    fatGrams: roundOne(fatGrams),
    carbsGrams: roundOne(carbsGrams),
  };
}

@Component({
  selector: 'app-food-diary-page',
  imports: [
    DecimalPipe,
    RouterLink,
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatProgressSpinnerModule,
    CalorieLimitCard,
  ],
  templateUrl: './food-diary-page.html',
  styleUrl: './food-diary-page.scss',
})
export class FoodDiaryPage {
  private readonly foodDiaryService = inject(FoodDiaryService);
  private readonly profileService = inject(ProfileService);
  private readonly notificationService = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly destroyRef = inject(DestroyRef);

  private readonly evaluateTrigger$ = new Subject<EvaluateCalorieLimitDto>();

  protected readonly todayDate = formatLocalIsoDate(new Date());
  protected readonly selectedDate = signal<string>(this.todayDate);
  protected readonly isTodaySelected = computed(() => this.selectedDate() === this.todayDate);

  protected readonly dailyLimitCalories = this.profileService.dailyCalorieTarget;
  protected readonly macroTargets = this.profileService.macroTargets;

  protected readonly calorieLimitStatus = signal<CalorieLimitStatusDto | null>(null);
  protected readonly isEvaluatingLimit = signal<boolean>(false);
  protected readonly limitError = signal<string | null>(null);
  protected readonly deletingEntryIds = signal<ReadonlySet<string>>(new Set());

  protected readonly dayEntries = computed<FoodDiaryEntryResponseDto[]>(() => {
    const date = this.selectedDate();
    return this.foodDiaryService.entriesForDate(date);
  });

  protected readonly dailyTotals = computed<MacroTotals>(() => sumNutrition(this.dayEntries()));

  protected readonly macroBalancePercentages = computed(() => {
    const totals = this.dailyTotals();
    const proteinKcal = totals.proteinGrams * 4;
    const fatKcal = totals.fatGrams * 9;
    const carbsKcal = totals.carbsGrams * 4;
    const macroKcalSum = proteinKcal + fatKcal + carbsKcal;

    if (macroKcalSum <= 0) {
      return { protein: 0, fat: 0, carbs: 0 };
    }

    const protein = Math.round((proteinKcal / macroKcalSum) * 100);
    const fat = Math.round((fatKcal / macroKcalSum) * 100);
    const carbs = Math.max(0, 100 - protein - fat);

    return { protein, fat, carbs };
  });

  protected readonly mealGroups = computed<MealGroupViewModel[]>(() => {
    const entries = this.dayEntries();
    return MEAL_TYPE_ORDER.map((mealType) => {
      const mealEntries = entries.filter((entry) => entry.mealType === mealType);
      return {
        mealType,
        label: MEAL_TYPE_LABELS[mealType],
        icon: MEAL_TYPE_ICONS[mealType],
        entries: mealEntries,
        totals: sumNutrition(mealEntries),
      };
    });
  });

  constructor() {
    this.foodDiaryService.syncWithCurrentUser();

    this.profileService
      .loadProfile()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ error: () => {} });

    this.evaluateTrigger$
      .pipe(
        distinctUntilChanged(
          (prev, curr) =>
            prev.consumedCalories === curr.consumedCalories &&
            prev.dailyLimitCalories === curr.dailyLimitCalories,
        ),
        tap(() => {
          this.isEvaluatingLimit.set(true);
          this.limitError.set(null);
        }),
        switchMap((dto) =>
          this.foodDiaryService.evaluateCalorieLimit(dto).pipe(
            catchError((error: unknown) => {
              this.limitError.set(extractApiError(error).message);
              return of<CalorieLimitStatusDto | null>(null);
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((status) => {
        if (status !== null) {
          this.calorieLimitStatus.set(status);
        }
        this.isEvaluatingLimit.set(false);
      });

    effect(() => {
      const consumedCalories = this.dailyTotals().calories;
      const dailyLimitCalories = this.dailyLimitCalories();
      if (dailyLimitCalories > 0) {
        untracked(() => {
          this.evaluateTrigger$.next({ consumedCalories, dailyLimitCalories });
        });
      }
    });
  }

  protected goToPreviousDay(): void {
    this.selectedDate.update((current) => shiftLocalIsoDate(current, -1));
  }

  protected goToNextDay(): void {
    this.selectedDate.update((current) => shiftLocalIsoDate(current, 1));
  }

  protected goToToday(): void {
    this.selectedDate.set(this.todayDate);
  }

  protected onDateInputChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (/^\d{4}-\d{2}-\d{2}$/.test(input.value)) {
      this.selectedDate.set(input.value);
    }
  }

  protected openAddModal(mealType?: MealType): void {
    const data: DiaryEntryModalData = {
      mode: 'create',
      date: this.selectedDate(),
      mealType,
    };

    this.dialog.open<DiaryEntryModal, DiaryEntryModalData, FoodDiaryEntryResponseDto | undefined>(
      DiaryEntryModal,
      {
        data,
        width: '560px',
        maxWidth: '95vw',
        autoFocus: false,
      },
    );
  }

  protected openEditModal(entry: FoodDiaryEntryResponseDto): void {
    const data: DiaryEntryModalData = {
      mode: 'edit',
      date: entry.date,
      mealType: entry.mealType,
      entry,
    };

    this.dialog.open<DiaryEntryModal, DiaryEntryModalData, FoodDiaryEntryResponseDto | undefined>(
      DiaryEntryModal,
      {
        data,
        width: '560px',
        maxWidth: '95vw',
        autoFocus: false,
      },
    );
  }

  protected openDuplicateModal(mealType: MealType): void {
    const data: DuplicateMealModalData = {
      sourceDate: this.selectedDate(),
      sourceMealType: mealType,
    };

    const dialogRef = this.dialog.open<
      DuplicateMealModal,
      DuplicateMealModalData,
      DuplicateMealModalResult | undefined
    >(DuplicateMealModal, {
      data,
      width: '500px',
      maxWidth: '95vw',
      autoFocus: false,
    });

    dialogRef
      .afterClosed()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => {
        if (!result) {
          return;
        }

        this.notificationService.showSuccess(formatCopiedEntriesToast(result.entries.length));

        if (result.navigateToTarget) {
          this.selectedDate.set(result.targetDate);
        }
      });
  }

  protected isDeletingEntry(id: string): boolean {
    return this.deletingEntryIds().has(id);
  }

  protected deleteEntry(entry: FoodDiaryEntryResponseDto): void {
    if (this.isDeletingEntry(entry.id)) {
      return;
    }

    this.deletingEntryIds.update((current) => {
      const next = new Set(current);
      next.add(entry.id);
      return next;
    });

    this.foodDiaryService
      .deleteEntry(entry.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.clearDeletingEntry(entry.id);
          this.notificationService.showSuccess('Запис видалено зі щоденника');
        },
        error: () => {
          this.clearDeletingEntry(entry.id);
        },
      });
  }

  protected macroProgressPercent(actual: number, target: number | null): number {
    if (!target || target <= 0) {
      return actual > 0 ? 100 : 0;
    }
    return Math.min(100, Math.max(0, Math.round((actual / target) * 100)));
  }

  private clearDeletingEntry(id: string): void {
    this.deletingEntryIds.update((current) => {
      const next = new Set(current);
      next.delete(id);
      return next;
    });
  }
}
