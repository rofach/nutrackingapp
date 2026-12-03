import { DecimalPipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  FormControl,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import {
  catchError,
  debounceTime,
  distinctUntilChanged,
  finalize,
  of,
  switchMap,
  tap,
} from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { NotificationService } from '../../core/services/notification.service';
import {
  DailyWaterProgressDto,
  WaterIntakeEntryResponseDto,
  WaterPreset,
} from '../water-tracking.models';
import { WaterTrackingService } from '../water-tracking.service';

const DAILY_GOAL_STORAGE_KEY = 'nutriflow.water.dailyGoalMl';
const DEFAULT_DAILY_GOAL_ML = 2000;
const MIN_DAILY_GOAL_ML = 1;
const MAX_DAILY_GOAL_ML = 20000;
const MIN_ENTRY_AMOUNT_ML = 1;
const MAX_ENTRY_AMOUNT_ML = 5000;

function formatLocalDate(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

function shiftLocalDate(isoDate: string, deltaDays: number): string {
  const parts = isoDate.split('-').map(Number);
  if (parts.length !== 3 || parts.some((n) => !Number.isInteger(n))) {
    return formatLocalDate(new Date());
  }
  const [year, month, day] = parts;
  return formatLocalDate(new Date(year, month - 1, day + deltaDays));
}

function loadSavedDailyGoal(): number {
  if (typeof localStorage === 'undefined') {
    return DEFAULT_DAILY_GOAL_ML;
  }

  try {
    const raw = localStorage.getItem(DAILY_GOAL_STORAGE_KEY);
    if (!raw) {
      return DEFAULT_DAILY_GOAL_ML;
    }
    const parsed = Number(raw);
    if (
      Number.isInteger(parsed) &&
      parsed >= MIN_DAILY_GOAL_ML &&
      parsed <= MAX_DAILY_GOAL_ML
    ) {
      return parsed;
    }
  } catch {
    return DEFAULT_DAILY_GOAL_ML;
  }

  return DEFAULT_DAILY_GOAL_ML;
}

function persistDailyGoal(goalMl: number): void {
  if (typeof localStorage === 'undefined') {
    return;
  }

  try {
    localStorage.setItem(DAILY_GOAL_STORAGE_KEY, goalMl.toString());
  } catch {
    // Ignore storage quota or privacy mode failures.
  }
}

function integerRangeValidator(min: number, max: number): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const raw: unknown = control.value;
    if (raw === null || raw === undefined || raw === '') {
      return null;
    }

    const numeric = typeof raw === 'number' ? raw : Number(String(raw).trim());
    if (!Number.isFinite(numeric) || !Number.isInteger(numeric) || numeric < min || numeric > max) {
      return { integerRange: { min, max, actual: raw } };
    }

    return null;
  };
}

function recalculateProgress(
  current: DailyWaterProgressDto,
  entries: WaterIntakeEntryResponseDto[],
  dailyGoalMl: number,
): DailyWaterProgressDto {
  const totalAmountMl = entries.reduce((sum, entry) => sum + entry.amountMl, 0);
  const progressPercent = Math.round((totalAmountMl / dailyGoalMl) * 1000) / 10;
  const remainingMl = Math.max(0, dailyGoalMl - totalAmountMl);

  return {
    ...current,
    entries,
    totalAmountMl,
    dailyGoalMl,
    progressPercent,
    remainingMl,
  };
}

@Component({
  imports: [
    DecimalPipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    MatProgressSpinnerModule,
  ],
  selector: 'app-water-tracker',
  templateUrl: './water-tracker.html',
  styleUrl: './water-tracker.scss',
})
export class WaterTracker {
  private readonly waterService = inject(WaterTrackingService);
  private readonly notificationService = inject(NotificationService);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  private readonly reloadTick = signal(0);

  protected readonly selectedDate = signal<string>(formatLocalDate(new Date()));
  protected readonly dailyGoalMl = signal<number>(loadSavedDailyGoal());
  protected readonly progress = signal<DailyWaterProgressDto | null>(null);

  protected readonly isLoading = signal<boolean>(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);
  protected readonly submittingPreset = signal<WaterPreset | null>(null);
  protected readonly isSubmittingCustom = signal<boolean>(false);
  protected readonly deletingId = signal<string | null>(null);

  protected readonly dailyGoalControl = new FormControl<number | null>(this.dailyGoalMl(), {
    validators: [
      Validators.required,
      integerRangeValidator(MIN_DAILY_GOAL_ML, MAX_DAILY_GOAL_ML),
    ],
  });

  protected readonly customForm = this.fb.group({
    amountMl: new FormControl<number | null>(null, {
      validators: [
        Validators.required,
        integerRangeValidator(MIN_ENTRY_AMOUNT_ML, MAX_ENTRY_AMOUNT_ML),
      ],
    }),
  });

  protected readonly isAdding = computed(
    () => this.submittingPreset() !== null || this.isSubmittingCustom(),
  );

  protected readonly isToday = computed(
    () => this.selectedDate() === formatLocalDate(new Date()),
  );

  protected readonly barWidthPercent = computed(() => {
    const percent = this.progress()?.progressPercent ?? 0;
    return Math.min(100, Math.max(0, percent));
  });

  protected readonly isGoalReached = computed(
    () => (this.progress()?.progressPercent ?? 0) >= 100,
  );

  constructor() {
    toObservable(
      computed(() => ({
        date: this.selectedDate(),
        dailyGoalMl: this.dailyGoalMl(),
        tick: this.reloadTick(),
      })),
    )
      .pipe(
        tap(() => {
          this.isLoading.set(true);
          this.loadError.set(null);
        }),
        switchMap(({ date, dailyGoalMl }) =>
          this.waterService.getDailyProgress(date, dailyGoalMl).pipe(
            catchError((err: unknown) => {
              const apiError = extractApiError(err);
              this.loadError.set(apiError.message);
              return of<DailyWaterProgressDto | null>(null);
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((data) => {
        if (data !== null) {
          this.progress.set(data);
        }
        this.isLoading.set(false);
      });

    this.dailyGoalControl.valueChanges
      .pipe(
        debounceTime(350),
        distinctUntilChanged(),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((value) => {
        this.applyDailyGoalIfValid(value);
      });
  }

  protected goToPreviousDay(): void {
    this.actionError.set(null);
    this.selectedDate.update((date) => shiftLocalDate(date, -1));
  }

  protected goToNextDay(): void {
    this.actionError.set(null);
    this.selectedDate.update((date) => shiftLocalDate(date, 1));
  }

  protected goToToday(): void {
    this.actionError.set(null);
    this.selectedDate.set(formatLocalDate(new Date()));
  }

  protected onDateInputChange(event: Event): void {
    const input = event.target as HTMLInputElement | null;
    const nextDate = input?.value?.trim() ?? '';
    if (!/^\d{4}-\d{2}-\d{2}$/.test(nextDate)) {
      if (input) {
        input.value = this.selectedDate();
      }
      return;
    }

    this.actionError.set(null);
    this.selectedDate.set(nextDate);
  }

  protected onDailyGoalCommit(): void {
    this.dailyGoalControl.markAsTouched();
    this.applyDailyGoalIfValid(this.dailyGoalControl.value);
  }

  protected addPreset(preset: WaterPreset): void {
    if (this.isAdding()) {
      return;
    }

    this.actionError.set(null);
    this.submittingPreset.set(preset);

    const targetDate = this.selectedDate();
    this.waterService
      .createEntry({ preset, date: targetDate })
      .pipe(
        finalize(() => this.submittingPreset.set(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (created) => {
          this.applyOptimisticCreate(created, targetDate);
          this.notificationService.showSuccess(`Додано +${created.amountMl} мл води`);
          this.refreshProgress();
        },
        error: (err: unknown) => {
          this.actionError.set(extractApiError(err).message);
        },
      });
  }

  protected onSubmitCustom(): void {
    if (this.isAdding()) {
      return;
    }

    if (this.customForm.invalid) {
      this.customForm.markAllAsTouched();
      return;
    }

    const rawAmount = this.customForm.controls.amountMl.value;
    const amountMl = rawAmount === null ? NaN : Number(rawAmount);
    if (
      !Number.isInteger(amountMl) ||
      amountMl < MIN_ENTRY_AMOUNT_ML ||
      amountMl > MAX_ENTRY_AMOUNT_ML
    ) {
      this.customForm.controls.amountMl.setErrors({ integerRange: true });
      this.customForm.markAllAsTouched();
      return;
    }

    this.actionError.set(null);
    this.isSubmittingCustom.set(true);

    const targetDate = this.selectedDate();
    this.waterService
      .createEntry({ amountMl, date: targetDate })
      .pipe(
        finalize(() => this.isSubmittingCustom.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (created) => {
          this.customForm.reset({ amountMl: null });
          this.customForm.markAsPristine();
          this.customForm.markAsUntouched();
          this.applyOptimisticCreate(created, targetDate);
          this.notificationService.showSuccess(`Додано +${created.amountMl} мл води`);
          this.refreshProgress();
        },
        error: (err: unknown) => {
          this.actionError.set(extractApiError(err).message);
        },
      });
  }

  protected deleteEntry(entry: WaterIntakeEntryResponseDto): void {
    if (this.deletingId() === entry.id) {
      return;
    }

    this.actionError.set(null);
    this.deletingId.set(entry.id);

    this.waterService
      .deleteEntry(entry.id)
      .pipe(
        finalize(() => {
          if (this.deletingId() === entry.id) {
            this.deletingId.set(null);
          }
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => {
          this.applyOptimisticDelete(entry.id);
          this.notificationService.showInfo(`Запис +${entry.amountMl} мл видалено`);
          this.refreshProgress();
        },
        error: (err: unknown) => {
          this.actionError.set(extractApiError(err).message);
        },
      });
  }

  protected retry(): void {
    this.actionError.set(null);
    this.refreshProgress();
  }

  protected dismissActionError(): void {
    this.actionError.set(null);
  }

  protected formatEntryTime(consumedAt: string): string {
    const hasTimezone = /([zZ]|[+-]\d{2}:\d{2})$/.test(consumedAt);
    const normalized = hasTimezone ? consumedAt : `${consumedAt}Z`;
    const parsed = new Date(normalized);
    if (Number.isNaN(parsed.getTime())) {
      return '--:--';
    }
    return parsed.toLocaleTimeString('uk-UA', {
      hour: '2-digit',
      minute: '2-digit',
    });
  }

  protected hasCustomError(): boolean {
    const control = this.customForm.controls.amountMl;
    return control.invalid && (control.touched || control.dirty);
  }

  protected getCustomAmountError(): string | null {
    const control = this.customForm.controls.amountMl;
    if (!control.invalid || (!control.touched && !control.dirty)) {
      return null;
    }
    if (control.hasError('required')) {
      return "Введіть об'єм води від 1 до 5000 мл";
    }
    return "Об'єм води має бути від 1 до 5000 мл";
  }

  protected hasGoalError(): boolean {
    return this.dailyGoalControl.invalid && (this.dailyGoalControl.touched || this.dailyGoalControl.dirty);
  }

  private applyDailyGoalIfValid(value: number | null): void {
    if (value === null || this.dailyGoalControl.invalid) {
      return;
    }

    const numeric = Number(value);
    if (
      !Number.isInteger(numeric) ||
      numeric < MIN_DAILY_GOAL_ML ||
      numeric > MAX_DAILY_GOAL_ML
    ) {
      return;
    }

    if (numeric === this.dailyGoalMl()) {
      return;
    }

    persistDailyGoal(numeric);
    this.dailyGoalMl.set(numeric);
  }

  private applyOptimisticCreate(
    created: WaterIntakeEntryResponseDto,
    targetDate: string,
  ): void {
    const current = this.progress();
    if (!current || current.date !== targetDate || created.date !== targetDate) {
      return;
    }

    const nextEntries = [...current.entries, created].sort((a, b) =>
      a.consumedAt.localeCompare(b.consumedAt) || a.id.localeCompare(b.id),
    );
    this.progress.set(recalculateProgress(current, nextEntries, this.dailyGoalMl()));
  }

  private applyOptimisticDelete(entryId: string): void {
    const current = this.progress();
    if (!current) {
      return;
    }

    const nextEntries = current.entries.filter((item) => item.id !== entryId);
    this.progress.set(recalculateProgress(current, nextEntries, this.dailyGoalMl()));
  }

  private refreshProgress(): void {
    this.reloadTick.update((count) => count + 1);
  }
}
