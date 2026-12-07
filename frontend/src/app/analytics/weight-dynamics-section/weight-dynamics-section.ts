import { DecimalPipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, input, signal } from '@angular/core';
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
import { catchError, finalize, of, switchMap, tap } from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { NotificationService } from '../../core/services/notification.service';
import {
  ReportMode,
  WeightDynamicsDto,
  WeightEntryResponseDto,
  WeightRangePreset,
} from '../analytics.models';
import { AnalyticsService } from '../analytics.service';

const MIN_WEIGHT_KG = 20;
const MAX_WEIGHT_KG = 400;
const MAX_NOTE_LENGTH = 500;

const CHART_WIDTH = 640;
const CHART_HEIGHT = 220;
const CHART_PAD_LEFT = 46;
const CHART_PAD_RIGHT = 20;
const CHART_PAD_TOP = 18;
const CHART_PAD_BOTTOM = 34;

interface WeightChartPoint {
  id: string;
  x: number;
  y: number;
  date: string;
  shortDate: string;
  weightKg: number;
  note: string | null;
}

interface WeightChartData {
  points: WeightChartPoint[];
  polylinePoints: string;
  areaPath: string;
  gridLines: { y: number; label: string }[];
  xLabels: { x: number; label: string }[];
}

function formatLocalDate(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function shiftLocalDate(isoDate: string, deltaDays: number): string {
  const parts = isoDate.split('-').map(Number);
  if (parts.length !== 3 || parts.some((n) => !Number.isInteger(n))) {
    return formatLocalDate(new Date());
  }
  return formatLocalDate(new Date(parts[0], parts[1] - 1, parts[2] + deltaDays));
}

function formatShortDate(isoDate: string): string {
  const parts = isoDate.split('-');
  return parts.length === 3 ? `${parts[2]}.${parts[1]}` : isoDate;
}

function numberRangeValidator(min: number, max: number): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const raw: unknown = control.value;
    if (raw === null || raw === undefined || raw === '') {
      return null;
    }
    const numeric = typeof raw === 'number' ? raw : Number(String(raw).replace(',', '.').trim());
    if (!Number.isFinite(numeric) || numeric < min || numeric > max) {
      return { numberRange: { min, max, actual: raw } };
    }
    return null;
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
  selector: 'app-weight-dynamics-section',
  templateUrl: './weight-dynamics-section.html',
  styleUrl: './weight-dynamics-section.scss',
})
export class WeightDynamicsSection {
  readonly reportMode = input.required<ReportMode>();
  readonly periodStartDate = input.required<string>();
  readonly periodEndDate = input.required<string>();
  readonly hasPeriodError = input<boolean>(false);

  private readonly analyticsService = inject(AnalyticsService);
  private readonly notificationService = inject(NotificationService);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  private readonly reloadTick = signal(0);
  protected readonly todayIso = formatLocalDate(new Date());

  protected readonly weightRangePreset = signal<WeightRangePreset>('30d');
  protected readonly weightDynamics = signal<WeightDynamicsDto | null>(null);
  protected readonly isLoading = signal<boolean>(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);
  protected readonly isSubmitting = signal<boolean>(false);
  protected readonly deletingId = signal<string | null>(null);
  protected readonly hoveredPointId = signal<string | null>(null);

  protected readonly weightForm = this.fb.group({
    weightKg: new FormControl<number | null>(null, {
      validators: [Validators.required, numberRangeValidator(MIN_WEIGHT_KG, MAX_WEIGHT_KG)],
    }),
    date: new FormControl<string>(this.todayIso, {
      nonNullable: true,
      validators: [Validators.required, Validators.pattern(/^\d{4}-\d{2}-\d{2}$/)],
    }),
    note: new FormControl<string>('', {
      nonNullable: true,
      validators: [Validators.maxLength(MAX_NOTE_LENGTH)],
    }),
  });

  protected readonly effectiveRange = computed<{ startDate: string; endDate: string }>(() => {
    const preset = this.weightRangePreset();
    if (preset === 'period' && this.reportMode() === 'period' && !this.hasPeriodError()) {
      return { startDate: this.periodStartDate(), endDate: this.periodEndDate() };
    }
    const endDate = this.todayIso;
    const daysBack = preset === '7d' ? 6 : preset === '90d' ? 89 : 29;
    return { startDate: shiftLocalDate(endDate, -daysBack), endDate };
  });

  protected readonly reversedEntries = computed<WeightEntryResponseDto[]>(() => {
    const entries = this.weightDynamics()?.entries ?? [];
    return [...entries].reverse();
  });

  protected readonly chart = computed<WeightChartData | null>(() => {
    const entries = this.weightDynamics()?.entries ?? [];
    if (entries.length === 0) {
      return null;
    }

    const plotW = CHART_WIDTH - CHART_PAD_LEFT - CHART_PAD_RIGHT;
    const plotH = CHART_HEIGHT - CHART_PAD_TOP - CHART_PAD_BOTTOM;
    const weights = entries.map((e) => e.weightKg);
    const rawMin = Math.min(...weights);
    const rawMax = Math.max(...weights);
    const spread = rawMax - rawMin;
    const pad = spread < 1 ? 1.5 : spread * 0.18;
    const minVal = Math.max(0, Math.floor((rawMin - pad) * 2) / 2);
    const maxVal = Math.ceil((rawMax + pad) * 2) / 2;
    const valSpan = Math.max(0.5, maxVal - minVal);

    const points: WeightChartPoint[] = entries.map((entry, idx) => {
      const x =
        entries.length === 1
          ? CHART_PAD_LEFT + plotW / 2
          : CHART_PAD_LEFT + (idx / (entries.length - 1)) * plotW;
      const y = CHART_PAD_TOP + ((maxVal - entry.weightKg) / valSpan) * plotH;
      return {
        id: entry.id,
        x: Math.round(x * 10) / 10,
        y: Math.round(y * 10) / 10,
        date: entry.date,
        shortDate: formatShortDate(entry.date),
        weightKg: entry.weightKg,
        note: entry.note,
      };
    });

    const polylinePoints = points.map((p) => `${p.x},${p.y}`).join(' ');
    const baselineY = CHART_PAD_TOP + plotH;
    const areaPath =
      points.length > 1
        ? `M ${points[0].x} ${baselineY} ` +
          points.map((p) => `L ${p.x} ${p.y}`).join(' ') +
          ` L ${points[points.length - 1].x} ${baselineY} Z`
        : '';

    const gridLines: { y: number; label: string }[] = [];
    for (let i = 0; i <= 4; i++) {
      const ratio = i / 4;
      gridLines.push({
        y: Math.round((CHART_PAD_TOP + ratio * plotH) * 10) / 10,
        label: (maxVal - ratio * valSpan).toFixed(1),
      });
    }

    const maxXLabels = 6;
    const xLabels: { x: number; label: string }[] = [];
    if (points.length <= maxXLabels) {
      for (const p of points) {
        xLabels.push({ x: p.x, label: p.shortDate });
      }
    } else {
      const step = (points.length - 1) / (maxXLabels - 1);
      for (let i = 0; i < maxXLabels; i++) {
        const p = points[Math.round(i * step)];
        xLabels.push({ x: p.x, label: p.shortDate });
      }
    }

    return { points, polylinePoints, areaPath, gridLines, xLabels };
  });

  protected readonly activePoint = computed<WeightChartPoint | null>(() => {
    const c = this.chart();
    if (!c || c.points.length === 0) {
      return null;
    }
    const id = this.hoveredPointId();
    return (id ? c.points.find((p) => p.id === id) : null) ?? c.points[c.points.length - 1];
  });

  protected readonly chartViewBox = `0 0 ${CHART_WIDTH} ${CHART_HEIGHT}`;
  protected readonly chartPadLeft = CHART_PAD_LEFT;
  protected readonly chartRightEdge = CHART_WIDTH - CHART_PAD_RIGHT;
  protected readonly chartLabelY = CHART_HEIGHT - 10;

  constructor() {
    toObservable(
      computed(() => ({
        range: this.effectiveRange(),
        tick: this.reloadTick(),
      })),
    )
      .pipe(
        tap(() => {
          this.isLoading.set(true);
          this.loadError.set(null);
        }),
        switchMap(({ range }) =>
          this.analyticsService.getWeightDynamics(range.startDate, range.endDate).pipe(
            catchError((err: unknown) => {
              this.loadError.set(extractApiError(err).message);
              return of<WeightDynamicsDto | null>(null);
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((data) => {
        if (data !== null) {
          this.weightDynamics.set(data);
        }
        this.isLoading.set(false);
      });
  }

  protected setRangePreset(preset: WeightRangePreset): void {
    this.weightRangePreset.set(preset);
  }

  protected selectPoint(pointId: string): void {
    this.hoveredPointId.set(pointId);
  }

  protected retry(): void {
    this.actionError.set(null);
    this.reloadTick.update((n) => n + 1);
  }

  protected onSubmit(): void {
    if (this.isSubmitting()) {
      return;
    }
    if (this.weightForm.invalid) {
      this.weightForm.markAllAsTouched();
      return;
    }

    const rawWeight = this.weightForm.controls.weightKg.value;
    const weightKg = rawWeight === null ? NaN : Number(rawWeight);
    if (!Number.isFinite(weightKg) || weightKg < MIN_WEIGHT_KG || weightKg > MAX_WEIGHT_KG) {
      this.weightForm.controls.weightKg.setErrors({ numberRange: true });
      this.weightForm.markAllAsTouched();
      return;
    }

    const date = this.weightForm.controls.date.value.trim();
    const note = this.weightForm.controls.note.value.trim();

    this.actionError.set(null);
    this.isSubmitting.set(true);

    this.analyticsService
      .createWeightEntry({ weightKg, date, note: note.length > 0 ? note : null })
      .pipe(
        finalize(() => this.isSubmitting.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (created) => {
          this.weightForm.reset({ weightKg: null, date: this.todayIso, note: '' });
          this.weightForm.markAsPristine();
          this.weightForm.markAsUntouched();
          this.notificationService.showSuccess(`Зважування ${created.weightKg} кг збережено`);
          this.reloadTick.update((n) => n + 1);
        },
        error: (err: unknown) => {
          this.actionError.set(extractApiError(err).message);
        },
      });
  }

  protected deleteEntry(entry: WeightEntryResponseDto): void {
    if (this.deletingId() === entry.id) {
      return;
    }
    this.actionError.set(null);
    this.deletingId.set(entry.id);

    this.analyticsService
      .deleteWeightEntry(entry.id)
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
          this.notificationService.showInfo(`Запис ваги ${entry.weightKg} кг видалено`);
          this.reloadTick.update((n) => n + 1);
        },
        error: (err: unknown) => {
          this.actionError.set(extractApiError(err).message);
        },
      });
  }

  protected formatDisplayDate(isoDate: string): string {
    const parts = isoDate.split('-');
    return parts.length === 3 ? `${parts[2]}.${parts[1]}.${parts[0]}` : isoDate;
  }

  protected hasWeightError(): boolean {
    const c = this.weightForm.controls.weightKg;
    return c.invalid && (c.touched || c.dirty);
  }

  protected getWeightErrorMessage(): string | null {
    const c = this.weightForm.controls.weightKg;
    if (!c.invalid || (!c.touched && !c.dirty)) {
      return null;
    }
    return c.hasError('required')
      ? `Введіть вагу від ${MIN_WEIGHT_KG} до ${MAX_WEIGHT_KG} кг`
      : `Вага має бути в межах від ${MIN_WEIGHT_KG} до ${MAX_WEIGHT_KG} кг`;
  }

  protected hasNoteError(): boolean {
    const c = this.weightForm.controls.note;
    return c.invalid && (c.touched || c.dirty);
  }
}
