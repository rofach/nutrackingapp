import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { ApiErrorDto } from '../../core/models/auth.models';
import { MEAL_TYPE_LABELS, MealType } from '../../core/models/profile.models';
import {
  DuplicateMealDto,
  FoodDiaryEntryResponseDto,
  MEAL_TYPE_ORDER,
} from '../food-diary.models';
import { FoodDiaryService } from '../food-diary.service';

export interface DuplicateMealModalData {
  sourceDate: string;
  sourceMealType: MealType;
}

export interface DuplicateMealModalResult {
  entries: FoodDiaryEntryResponseDto[];
  targetDate: string;
  navigateToTarget: boolean;
}

export type TargetMealTypeOption = 'SAME' | MealType;

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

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

function differentSlotValidator(control: AbstractControl): ValidationErrors | null {
  const sourceDate = control.get('sourceDate')?.value as string | undefined;
  const sourceMealType = control.get('sourceMealType')?.value as MealType | undefined;
  const targetDate = control.get('targetDate')?.value as string | undefined;
  const targetMealType = control.get('targetMealType')?.value as TargetMealTypeOption | undefined;

  if (!sourceDate || !targetDate || !sourceMealType || !targetMealType) {
    return null;
  }

  const effectiveTargetMealType = targetMealType === 'SAME' ? sourceMealType : targetMealType;
  if (sourceDate === targetDate && effectiveTargetMealType === sourceMealType) {
    return { sameSlot: true };
  }

  return null;
}

@Component({
  selector: 'app-duplicate-meal-modal',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './duplicate-meal-modal.html',
  styleUrl: './duplicate-meal-modal.scss',
})
export class DuplicateMealModal {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject(
    MatDialogRef<DuplicateMealModal, DuplicateMealModalResult | undefined>,
  );
  protected readonly data = inject<DuplicateMealModalData>(MAT_DIALOG_DATA);
  private readonly foodDiaryService = inject(FoodDiaryService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly mealOptions = MEAL_TYPE_ORDER.map((value) => ({
    value,
    label: MEAL_TYPE_LABELS[value],
  }));

  private readonly todayDate = formatLocalIsoDate(new Date());
  private readonly defaultTargetDate =
    this.data.sourceDate !== this.todayDate
      ? this.todayDate
      : shiftLocalIsoDate(this.todayDate, 1);

  protected readonly form = this.fb.nonNullable.group(
    {
      sourceDate: [
        this.data.sourceDate,
        [Validators.required, Validators.pattern(ISO_DATE_PATTERN)],
      ],
      sourceMealType: [this.data.sourceMealType, [Validators.required]],
      targetDate: [
        this.defaultTargetDate,
        [Validators.required, Validators.pattern(ISO_DATE_PATTERN)],
      ],
      targetMealType: ['SAME' as TargetMealTypeOption, [Validators.required]],
      navigateToTarget: [true],
    },
    { validators: [differentSlotValidator] },
  );

  protected readonly isSubmitting = signal<boolean>(false);
  protected readonly submitError = signal<ApiErrorDto | null>(null);

  constructor() {
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      if (this.submitError()) {
        this.submitError.set(null);
      }
    });
  }

  protected onCancel(): void {
    if (this.isSubmitting()) {
      return;
    }
    this.dialogRef.close();
  }

  protected onSubmit(): void {
    if (this.isSubmitting()) {
      return;
    }

    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }

    const raw = this.form.getRawValue();
    const dto: DuplicateMealDto = {
      sourceDate: raw.sourceDate,
      sourceMealType: raw.sourceMealType,
      targetDate: raw.targetDate,
      targetMealType: raw.targetMealType === 'SAME' ? null : raw.targetMealType,
    };

    this.isSubmitting.set(true);
    this.submitError.set(null);

    this.foodDiaryService
      .duplicateMeal(dto)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (entries) => {
          this.isSubmitting.set(false);
          this.dialogRef.close({
            entries,
            targetDate: raw.targetDate,
            navigateToTarget: raw.navigateToTarget,
          });
        },
        error: (error: unknown) => {
          this.isSubmitting.set(false);
          this.submitError.set(extractApiError(error));
        },
      });
  }
}
