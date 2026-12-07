import { DecimalPipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { catchError, of, switchMap } from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import {
  AnalyticsMealType,
  DailyAnalyticsReportDto,
  MealCalorieBreakdownDto,
  PeriodAnalyticsReportDto,
  PeriodPreset,
  ReportMode,
} from '../analytics.models';
import { AnalyticsService } from '../analytics.service';
import { WeightDynamicsSection } from '../weight-dynamics-section/weight-dynamics-section';

const DAILY_WATER_GOAL_STORAGE_KEY = 'nutriflow.water.dailyGoalMl';
const DEFAULT_WATER_GOAL_ML = 2000;
const MAX_RANGE_DAYS = 366;

const DONUT_RADIUS = 58;
const DONUT_CIRCUMFERENCE = 2 * Math.PI * DONUT_RADIUS;

interface DonutSegment {
  mealType: AnalyticsMealType;
  label: string;
  color: string;
  calories: number;
  percentage: number;
  entryCount: number;
  dashArray: string;
  dashOffset: number;
}

interface MetabolicStatusMeta {
  label: string;
  icon: string;
  tone: 'safe' | 'danger' | 'warning';
  description: string;
}

const MEAL_META: Record<AnalyticsMealType, { label: string; color: string }> = {
  Breakfast: { label: 'Сніданок', color: '#f59e0b' },
  Lunch: { label: 'Обід', color: '#10b981' },
  Dinner: { label: 'Вечеря', color: '#6366f1' },
  Snack: { label: 'Перекус', color: '#ec4899' },
};

const MICRONUTRIENT_LABELS: Record<string, string> = {
  VitaminA: 'Вітамін A',
  'Vitamin A': 'Вітамін A',
  VitaminC: 'Вітамін C',
  'Vitamin C': 'Вітамін C',
  VitaminD: 'Вітамін D',
  'Vitamin D': 'Вітамін D',
  VitaminB12: 'Вітамін B12',
  'Vitamin B12': 'Вітамін B12',
  Calcium: 'Кальцій',
  Iron: 'Залізо',
  Potassium: 'Калій',
  Sodium: 'Натрій',
};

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
  return formatLocalDate(new Date(parts[0], parts[1] - 1, parts[2] + deltaDays));
}

function diffDaysInclusive(startIso: string, endIso: string): number {
  const s = startIso.split('-').map(Number);
  const e = endIso.split('-').map(Number);
  if (s.length !== 3 || e.length !== 3) {
    return 0;
  }
  const startUtc = Date.UTC(s[0], s[1] - 1, s[2]);
  const endUtc = Date.UTC(e[0], e[1] - 1, e[2]);
  return Math.floor((endUtc - startUtc) / 86_400_000) + 1;
}

function loadSavedWaterGoal(): number {
  if (typeof localStorage === 'undefined') {
    return DEFAULT_WATER_GOAL_ML;
  }
  try {
    const raw = localStorage.getItem(DAILY_WATER_GOAL_STORAGE_KEY);
    const parsed = raw ? Number(raw) : NaN;
    if (Number.isInteger(parsed) && parsed >= 1 && parsed <= 20000) {
      return parsed;
    }
  } catch {
    return DEFAULT_WATER_GOAL_ML;
  }
  return DEFAULT_WATER_GOAL_ML;
}

@Component({
  imports: [
    DecimalPipe,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    MatProgressSpinnerModule,
    WeightDynamicsSection,
  ],
  selector: 'app-analytics-page',
  templateUrl: './analytics-page.html',
  styleUrl: './analytics-page.scss',
})
export class AnalyticsPage {
  private readonly analyticsService = inject(AnalyticsService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly reportReloadTick = signal(0);

  protected readonly todayIso = formatLocalDate(new Date());
  protected readonly dailyWaterGoalMl = signal<number>(loadSavedWaterGoal());

  protected readonly reportMode = signal<ReportMode>('daily');
  protected readonly selectedDate = signal<string>(this.todayIso);
  protected readonly periodPreset = signal<PeriodPreset>('7d');
  protected readonly periodStartDate = signal<string>(shiftLocalDate(this.todayIso, -6));
  protected readonly periodEndDate = signal<string>(this.todayIso);

  protected readonly dailyReport = signal<DailyAnalyticsReportDto | null>(null);
  protected readonly periodReport = signal<PeriodAnalyticsReportDto | null>(null);
  protected readonly isReportLoading = signal<boolean>(true);
  protected readonly reportLoadError = signal<string | null>(null);

  protected readonly isToday = computed(() => this.selectedDate() === this.todayIso);
  protected readonly donutRadius = DONUT_RADIUS;

  protected readonly periodValidationError = computed<string | null>(() => {
    if (this.reportMode() !== 'period') {
      return null;
    }
    const start = this.periodStartDate();
    const end = this.periodEndDate();
    if (!start || !end) {
      return 'Оберіть початкову та кінцеву дати періоду.';
    }
    if (start > end) {
      return 'Дата початку не може бути пізнішою за дату завершення.';
    }
    if (diffDaysInclusive(start, end) > MAX_RANGE_DAYS) {
      return `Інтервал дат не може перевищувати ${MAX_RANGE_DAYS} днів.`;
    }
    return null;
  });

  protected readonly activeReport = computed<DailyAnalyticsReportDto | PeriodAnalyticsReportDto | null>(
    () => (this.reportMode() === 'daily' ? this.dailyReport() : this.periodReport()),
  );

  protected readonly activePeriodReport = computed<PeriodAnalyticsReportDto | null>(() =>
    this.reportMode() === 'period' ? this.periodReport() : null,
  );

  protected readonly metabolicMeta = computed<MetabolicStatusMeta | null>(() => {
    const safety = this.activeReport()?.metabolicSafety;
    if (!safety) {
      return null;
    }
    switch (safety.status) {
      case 'CriticalDeficit':
        return {
          label: 'Критичний дефіцит калорій',
          icon: 'gpp_bad',
          tone: 'danger',
          description:
            'Добове споживання калорій опустилося нижче 60% від базового метаболізму (BMR). Рекомендується збільшити калорійність раціону.',
        };
      case 'CalorieSurplus':
        return {
          label: 'Профіцит калорій',
          icon: 'trending_up',
          tone: 'warning',
          description:
            'Споживання калорій перевищує денну норму більш ніж на 15%. Зверніть увагу на розмір порцій та баланс раціону.',
        };
      case 'MicronutrientDeficit':
        return {
          label: 'Дефіцит мікронутрієнтів',
          icon: 'science',
          tone: 'warning',
          description:
            'Виявлено тривалий дефіцит окремих вітамінів або мінералів (< 50% добової норми). Додайте різноманітні продукти.',
        };
      case 'WithinNorm':
      default:
        return {
          label: 'У межах норми',
          icon: 'verified_user',
          tone: 'safe',
          description:
            'Споживання калорій відповідає безпечному діапазону відносно вашого BMR та денної цілі.',
        };
    }
  });

  protected readonly mealTotalCalories = computed(() => {
    const breakdown = this.activeReport()?.mealBreakdown ?? [];
    return breakdown.reduce((sum, item) => sum + item.calories, 0);
  });

  protected readonly donutSegments = computed<DonutSegment[]>(() => {
    const breakdown: MealCalorieBreakdownDto[] = this.activeReport()?.mealBreakdown ?? [];
    const total = breakdown.reduce((sum, item) => sum + item.calories, 0);
    let accumulatedRatio = 0;

    return breakdown.map((item) => {
      const meta = MEAL_META[item.mealType] ?? { label: item.mealType, color: '#9ca3af' };
      const ratio = total > 0 ? item.calories / total : 0;
      const segmentLength = ratio * DONUT_CIRCUMFERENCE;
      const dashOffset = -accumulatedRatio * DONUT_CIRCUMFERENCE;
      accumulatedRatio += ratio;

      return {
        mealType: item.mealType,
        label: meta.label,
        color: meta.color,
        calories: item.calories,
        percentage: item.percentageOfTotal,
        entryCount: item.entryCount,
        dashArray: `${segmentLength.toFixed(2)} ${(DONUT_CIRCUMFERENCE - segmentLength).toFixed(2)}`,
        dashOffset,
      };
    });
  });

  constructor() {
    toObservable(
      computed(() => ({
        mode: this.reportMode(),
        date: this.selectedDate(),
        startDate: this.periodStartDate(),
        endDate: this.periodEndDate(),
        waterGoal: this.dailyWaterGoalMl(),
        validationError: this.periodValidationError(),
        tick: this.reportReloadTick(),
      })),
    )
      .pipe(
        switchMap(({ mode, date, startDate, endDate, waterGoal, validationError }) => {
          if (validationError) {
            this.isReportLoading.set(false);
            this.reportLoadError.set(null);
            return of<{ mode: ReportMode; daily?: DailyAnalyticsReportDto; period?: PeriodAnalyticsReportDto } | null>(null);
          }

          this.isReportLoading.set(true);
          this.reportLoadError.set(null);

          if (mode === 'daily') {
            return this.analyticsService.getDailyReport(date, waterGoal).pipe(
              switchMap((daily) => of({ mode, daily })),
              catchError((err: unknown) => {
                this.reportLoadError.set(extractApiError(err).message);
                return of(null);
              }),
            );
          }

          return this.analyticsService.getPeriodReport(startDate, endDate, waterGoal).pipe(
            switchMap((period) => of({ mode, period })),
            catchError((err: unknown) => {
              this.reportLoadError.set(extractApiError(err).message);
              return of(null);
            }),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result?.mode === 'daily' && result.daily) {
          this.dailyReport.set(result.daily);
        } else if (result?.mode === 'period' && result.period) {
          this.periodReport.set(result.period);
        }
        this.isReportLoading.set(false);
      });
  }

  protected setReportMode(mode: ReportMode): void {
    this.reportMode.set(mode);
  }

  protected goToPreviousDay(): void {
    this.selectedDate.update((d) => shiftLocalDate(d, -1));
  }

  protected goToNextDay(): void {
    this.selectedDate.update((d) => shiftLocalDate(d, 1));
  }

  protected goToToday(): void {
    this.selectedDate.set(this.todayIso);
  }

  protected onDailyDateChange(event: Event): void {
    const input = event.target as HTMLInputElement | null;
    const next = input?.value?.trim() ?? '';
    if (!/^\d{4}-\d{2}-\d{2}$/.test(next)) {
      if (input) {
        input.value = this.selectedDate();
      }
      return;
    }
    this.selectedDate.set(next);
  }

  protected selectPeriodPreset(preset: PeriodPreset): void {
    this.periodPreset.set(preset);
    if (preset === '7d') {
      this.periodEndDate.set(this.todayIso);
      this.periodStartDate.set(shiftLocalDate(this.todayIso, -6));
    } else if (preset === '30d') {
      this.periodEndDate.set(this.todayIso);
      this.periodStartDate.set(shiftLocalDate(this.todayIso, -29));
    }
  }

  protected onPeriodStartChange(event: Event): void {
    const input = event.target as HTMLInputElement | null;
    const next = input?.value?.trim() ?? '';
    if (/^\d{4}-\d{2}-\d{2}$/.test(next)) {
      this.periodPreset.set('custom');
      this.periodStartDate.set(next);
    }
  }

  protected onPeriodEndChange(event: Event): void {
    const input = event.target as HTMLInputElement | null;
    const next = input?.value?.trim() ?? '';
    if (/^\d{4}-\d{2}-\d{2}$/.test(next)) {
      this.periodPreset.set('custom');
      this.periodEndDate.set(next);
    }
  }

  protected retryReport(): void {
    this.reportReloadTick.update((n) => n + 1);
  }

  protected clampPercent(value: number | null | undefined): number {
    if (value === null || value === undefined || !Number.isFinite(value)) {
      return 0;
    }
    return Math.min(100, Math.max(0, value));
  }

  protected getMicronutrientLabel(name: string): string {
    return MICRONUTRIENT_LABELS[name] ?? name;
  }

  protected formatDisplayDate(isoDate: string): string {
    const parts = isoDate.split('-');
    return parts.length === 3 ? `${parts[2]}.${parts[1]}.${parts[0]}` : isoDate;
  }
}
