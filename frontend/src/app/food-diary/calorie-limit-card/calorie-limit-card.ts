import { DecimalPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { CalorieLimitStatus } from '../../core/models/profile.models';
import { CalorieLimitStatusDto } from '../food-diary.models';

@Component({
  selector: 'app-calorie-limit-card',
  imports: [DecimalPipe, MatIconModule, MatProgressSpinnerModule],
  templateUrl: './calorie-limit-card.html',
  styleUrl: './calorie-limit-card.scss',
})
export class CalorieLimitCard {
  readonly status = input<CalorieLimitStatusDto | null>(null);
  readonly consumedCalories = input<number>(0);
  readonly dailyLimitCalories = input<number>(2000);
  readonly isLoading = input<boolean>(false);
  readonly errorMessage = input<string | null>(null);

  protected readonly effectiveConsumed = computed(
    () => this.status()?.consumedCalories ?? Math.max(0, this.consumedCalories()),
  );

  protected readonly effectiveLimit = computed(() => {
    const fromStatus = this.status()?.dailyLimitCalories;
    if (fromStatus !== undefined && fromStatus > 0) {
      return fromStatus;
    }
    const raw = this.dailyLimitCalories();
    return raw > 0 ? raw : 2000;
  });

  protected readonly effectivePercentage = computed(() => {
    const fromStatus = this.status()?.percentageUsed;
    if (fromStatus !== undefined) {
      return fromStatus;
    }
    const limit = this.effectiveLimit();
    const consumed = this.effectiveConsumed();
    return Math.round((consumed / limit) * 10000) / 100;
  });

  protected readonly effectiveStatus = computed<CalorieLimitStatus>(() => {
    const explicit = this.status()?.status;
    if (explicit) {
      return explicit;
    }
    const consumed = this.effectiveConsumed();
    const limit = this.effectiveLimit();
    if (consumed > limit) {
      return 'Exceeded';
    }
    if (consumed >= 0.8 * limit) {
      return 'Warning';
    }
    return 'Normal';
  });

  protected readonly remainingCalories = computed(() =>
    Math.max(0, Math.round((this.effectiveLimit() - this.effectiveConsumed()) * 10) / 10),
  );

  protected readonly exceededCalories = computed(() => {
    const fromStatus = this.status()?.exceededByCalories;
    if (fromStatus !== undefined) {
      return fromStatus;
    }
    return Math.max(0, Math.round((this.effectiveConsumed() - this.effectiveLimit()) * 10) / 10);
  });

  protected readonly progressWidthPercent = computed(() =>
    Math.min(100, Math.max(0, this.effectivePercentage())),
  );

  protected readonly statusLabel = computed(() => {
    switch (this.effectiveStatus()) {
      case 'Warning':
        return 'Наближення до ліміту';
      case 'Exceeded':
        return 'Ліміт перевищено';
      default:
        return 'У межах норми';
    }
  });
}
