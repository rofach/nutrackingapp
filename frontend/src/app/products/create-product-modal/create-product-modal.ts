import { Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { finalize } from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { ApiErrorDto } from '../../core/models/auth.models';
import {
  DIETARY_RESTRICTION_LABELS,
  DietaryRestriction,
} from '../../core/models/profile.models';
import { ProductService } from '../product';
import { CreateProductRequest, Product } from '../product.model';

function nonWhitespaceValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value;
  if (typeof value === 'string' && value.length > 0 && value.trim().length === 0) {
    return { whitespace: true };
  }
  return null;
}

@Component({
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatProgressSpinnerModule,
    ReactiveFormsModule,
  ],
  selector: 'app-create-product-modal',
  styleUrl: './create-product-modal.scss',
  templateUrl: './create-product-modal.html',
})
export class CreateProductModal {
  private readonly fb = inject(FormBuilder);
  private readonly productService = inject(ProductService);
  private readonly dialogRef = inject(MatDialogRef<CreateProductModal, Product | undefined>);

  protected readonly isSubmitting = signal(false);
  protected readonly serverError = signal<ApiErrorDto | null>(null);
  protected readonly selectedRestrictions = signal<DietaryRestriction[]>([]);

  protected readonly restrictionOptions: ReadonlyArray<{
    value: DietaryRestriction;
    label: string;
  }> = (Object.entries(DIETARY_RESTRICTION_LABELS) as [DietaryRestriction, string][]).map(
    ([value, label]) => ({ value, label }),
  );

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, nonWhitespaceValidator, Validators.maxLength(200)]],
    category: ['', [Validators.maxLength(100)]],
    calories: this.fb.control<number | null>(null, [Validators.required, Validators.min(0)]),
    proteinGrams: this.fb.control<number | null>(null, [Validators.required, Validators.min(0)]),
    fatGrams: this.fb.control<number | null>(null, [Validators.required, Validators.min(0)]),
    carbsGrams: this.fb.control<number | null>(null, [Validators.required, Validators.min(0)]),
  });

  protected isRestrictionSelected(value: DietaryRestriction): boolean {
    return this.selectedRestrictions().includes(value);
  }

  protected toggleRestriction(value: DietaryRestriction): void {
    if (this.isSubmitting()) {
      return;
    }

    this.selectedRestrictions.update((current) =>
      current.includes(value)
        ? current.filter((item) => item !== value)
        : [...current, value],
    );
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

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.serverError.set(null);
    this.isSubmitting.set(true);
    this.dialogRef.disableClose = true;

    const raw = this.form.getRawValue();
    const restrictions = this.selectedRestrictions();

    const dto: CreateProductRequest = {
      name: raw.name.trim(),
      category: raw.category.trim().length > 0 ? raw.category.trim() : null,
      calories: Number(raw.calories),
      proteinGrams: Number(raw.proteinGrams),
      fatGrams: Number(raw.fatGrams),
      carbsGrams: Number(raw.carbsGrams),
      restrictedFor: restrictions.length > 0 ? restrictions : null,
    };

    this.productService
      .createProduct(dto)
      .pipe(
        finalize(() => {
          this.isSubmitting.set(false);
          this.dialogRef.disableClose = false;
        }),
      )
      .subscribe({
        next: (created) => {
          this.dialogRef.close(created);
        },
        error: (err: unknown) => {
          this.serverError.set(extractApiError(err));
        },
      });
  }
}
