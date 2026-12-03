import { DecimalPipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  FormControl,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import {
  Subject,
  catchError,
  debounceTime,
  distinctUntilChanged,
  map,
  merge,
  of,
  switchMap,
  tap,
} from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { ApiErrorDto } from '../../core/models/auth.models';
import { MEAL_TYPE_LABELS, MealType } from '../../core/models/profile.models';
import { NotificationService } from '../../core/services/notification.service';
import {
  EXTERNAL_SEARCH_MAX_ATTEMPTS,
  mergeUniqueProducts,
  ProductService,
} from '../../products/product';
import { EMPTY_PRODUCT_ID, Product } from '../../products/product.model';
import {
  CreateFoodDiaryEntryDto,
  FoodDiaryEntryResponseDto,
  MEAL_TYPE_ORDER,
  UpdateFoodDiaryEntryDto,
} from '../food-diary.models';
import { FoodDiaryService } from '../food-diary.service';

export interface DiaryEntryModalData {
  mode: 'create' | 'edit';
  date: string;
  mealType?: MealType;
  entry?: FoodDiaryEntryResponseDto;
}

interface ModalSearchContext {
  term: string;
  localOnly: boolean;
}

function validWeightValidator(control: AbstractControl): ValidationErrors | null {
  const raw = control.value;
  if (raw === null || raw === undefined || raw === '') {
    return null;
  }
  const num = Number(raw);
  if (Number.isNaN(num) || num <= 0) {
    return { weightMin: true };
  }
  if (num > 10000) {
    return { weightMax: true };
  }
  return null;
}

function roundOneDecimal(value: number): number {
  return Math.round(value * 10) / 10;
}

function buildFallbackProductFromEntry(entry: FoodDiaryEntryResponseDto): Product {
  const factor = entry.weightGrams > 0 ? 100 / entry.weightGrams : 0;
  return {
    id: entry.productId,
    name: entry.productName,
    category: '',
    calories: roundOneDecimal(entry.calories * factor),
    proteinGrams: roundOneDecimal(entry.proteinGrams * factor),
    fatGrams: roundOneDecimal(entry.fatGrams * factor),
    carbsGrams: roundOneDecimal(entry.carbsGrams * factor),
  };
}

@Component({
  selector: 'app-diary-entry-modal',
  imports: [
    DecimalPipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './diary-entry-modal.html',
  styleUrl: './diary-entry-modal.scss',
})
export class DiaryEntryModal {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject(
    MatDialogRef<DiaryEntryModal, FoodDiaryEntryResponseDto | undefined>,
  );
  protected readonly data = inject<DiaryEntryModalData>(MAT_DIALOG_DATA);
  private readonly productService = inject(ProductService);
  private readonly foodDiaryService = inject(FoodDiaryService);
  private readonly notificationService = inject(NotificationService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly localSearchTrigger$ = new Subject<ModalSearchContext>();
  private readonly externalSearchTrigger$ = new Subject<ModalSearchContext>();
  private activeExternalTermKey = '';
  private latestExternalResults: Product[] = [];

  protected readonly isEditMode = this.data.mode === 'edit' && Boolean(this.data.entry);
  protected readonly mealOptions = MEAL_TYPE_ORDER.map((value) => ({
    value,
    label: MEAL_TYPE_LABELS[value],
  }));

  protected readonly searchControl = new FormControl(
    this.isEditMode ? (this.data.entry?.productName ?? '') : '',
    { nonNullable: true },
  );

  protected readonly form = this.fb.nonNullable.group({
    weightGrams: [
      this.isEditMode ? (this.data.entry?.weightGrams ?? 100) : 100,
      [Validators.required, validWeightValidator],
    ],
    mealType: [
      this.isEditMode
        ? (this.data.entry?.mealType ?? this.data.mealType ?? 'Breakfast')
        : (this.data.mealType ?? 'Breakfast'),
      [Validators.required],
    ],
    date: [
      this.isEditMode ? (this.data.entry?.date ?? this.data.date) : this.data.date,
      [Validators.required, Validators.pattern(/^\d{4}-\d{2}-\d{2}$/)],
    ],
  });

  private readonly currentWeightSignal = toSignal(
    this.form.controls.weightGrams.valueChanges,
    { initialValue: this.form.controls.weightGrams.value },
  );

  protected readonly searchQuery = toSignal(this.searchControl.valueChanges, {
    initialValue: this.searchControl.value,
  });

  protected readonly localOnly = signal<boolean>(false);
  protected readonly localProducts = signal<Product[]>([]);
  protected readonly products = signal<Product[]>([]);
  protected readonly isSearching = signal<boolean>(true);
  protected readonly isExternalSearching = signal<boolean>(false);
  protected readonly externalRetryAttempt = signal<number>(1);
  protected readonly externalMaxAttempts = EXTERNAL_SEARCH_MAX_ATTEMPTS;
  protected readonly searchError = signal<string | null>(null);
  protected readonly externalSearchError = signal<string | null>(null);
  protected readonly selectedProduct = signal<Product | null>(
    this.isEditMode && this.data.entry ? buildFallbackProductFromEntry(this.data.entry) : null,
  );
  protected readonly productValidationError = signal<boolean>(false);
  protected readonly isSubmitting = signal<boolean>(false);
  protected readonly submitError = signal<ApiErrorDto | null>(null);

  protected readonly hasSearchQuery = computed(() => this.searchQuery().trim().length > 0);
  protected readonly isSelectedProductInList = computed(() => {
    const selected = this.selectedProduct();
    if (!selected) {
      return false;
    }
    const selectedKey = this.getProductKey(selected);
    return this.products().some((item) => this.getProductKey(item) === selectedKey);
  });

  protected readonly nutritionPreview = computed(() => {
    const product = this.selectedProduct();
    const weight = Number(this.currentWeightSignal());
    if (!product || Number.isNaN(weight) || weight <= 0 || weight > 10000) {
      return null;
    }

    return {
      calories: roundOneDecimal((product.calories * weight) / 100),
      proteinGrams: roundOneDecimal((product.proteinGrams * weight) / 100),
      fatGrams: roundOneDecimal((product.fatGrams * weight) / 100),
      carbsGrams: roundOneDecimal((product.carbsGrams * weight) / 100),
    };
  });

  constructor() {
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      if (this.submitError()) {
        this.submitError.set(null);
      }
    });

    const debouncedSearch$ = this.searchControl.valueChanges.pipe(
      map((raw) => raw.trim()),
      debounceTime(300),
      distinctUntilChanged(),
      map((term): ModalSearchContext => ({ term, localOnly: this.localOnly() })),
    );

    const initialContext: ModalSearchContext = {
      term: this.searchControl.value.trim(),
      localOnly: this.localOnly(),
    };

    const sharedTriggers$ = merge(of(initialContext), debouncedSearch$);

    merge(sharedTriggers$, this.localSearchTrigger$)
      .pipe(
        tap(() => {
          this.isSearching.set(true);
          this.searchError.set(null);
        }),
        switchMap(({ term }) =>
          this.productService.getProducts(term).pipe(
            catchError((error: unknown) => {
              this.searchError.set(extractApiError(error).message);
              return of<Product[] | null>(null);
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((localItems) => {
        if (localItems !== null) {
          this.localProducts.set(localItems);
          const merged =
            !this.localOnly() && this.hasSearchQuery()
              ? mergeUniqueProducts(localItems, this.latestExternalResults)
              : localItems;
          this.applySearchList(merged);
        }
        this.isSearching.set(false);
      });

    merge(sharedTriggers$, this.externalSearchTrigger$)
      .pipe(
        tap((ctx) => {
          const nextKey = ctx.term.toLowerCase();
          if (nextKey !== this.activeExternalTermKey) {
            this.activeExternalTermKey = nextKey;
            this.latestExternalResults = [];
          }

          this.externalSearchError.set(null);
          this.externalRetryAttempt.set(1);

          if (ctx.localOnly || ctx.term.length === 0) {
            this.isExternalSearching.set(false);
          } else {
            this.isExternalSearching.set(true);
          }
        }),
        switchMap((ctx) => {
          if (ctx.localOnly || ctx.term.length === 0) {
            return of<{ key: string; items: Product[] } | null>(null);
          }

          const key = ctx.term.toLowerCase();
          return this.productService
            .searchProductsExternalWithRetry(ctx.term, false, (attempt) => {
              this.externalRetryAttempt.set(attempt);
            })
            .pipe(
              map((items) => ({ key, items })),
              catchError((error: unknown) => {
                const apiError = extractApiError(error);
                this.externalSearchError.set(
                  apiError.code === 'ExternalApiUnavailable' ||
                    apiError.code === 'ExternalApiTimeout' ||
                    apiError.code === 'HTTP_503'
                    ? `Зовнішній пошук не відповів після ${this.externalMaxAttempts} спроб.`
                    : apiError.message || 'Не вдалося виконати зовнішній пошук.',
                );
                return of<{ key: string; items: Product[] } | null>(null);
              }),
            );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result && result.key === this.activeExternalTermKey && !this.localOnly()) {
          this.latestExternalResults = result.items;
          const merged = mergeUniqueProducts(this.localProducts(), result.items);
          this.applySearchList(merged);
        }
        this.isExternalSearching.set(false);
      });
  }

  protected getProductKey(product: Product): string {
    if (product.id && product.id !== EMPTY_PRODUCT_ID) {
      return product.id;
    }
    return product.externalId ? `ext:${product.externalId}` : `name:${product.name}`;
  }

  protected toggleLocalOnly(): void {
    this.localOnly.update((current) => !current);
    const ctx = this.currentContext();
    if (this.localOnly()) {
      this.latestExternalResults = [];
      this.externalSearchError.set(null);
      this.isExternalSearching.set(false);
      this.applySearchList(this.localProducts());
      return;
    }
    this.externalSearchTrigger$.next(ctx);
  }

  protected selectProduct(product: Product): void {
    this.selectedProduct.set(product);
    this.productValidationError.set(false);
    this.submitError.set(null);
  }

  protected clearSearch(): void {
    this.searchControl.setValue('');
  }

  protected retrySearch(): void {
    const ctx = this.currentContext();
    this.localSearchTrigger$.next(ctx);
    if (!ctx.localOnly && ctx.term.length > 0) {
      this.externalSearchTrigger$.next(ctx);
    }
  }

  protected retryExternalSearch(): void {
    const ctx = this.currentContext();
    if (!ctx.localOnly && ctx.term.length > 0) {
      this.externalSearchTrigger$.next(ctx);
    }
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
    const product = this.selectedProduct();
    this.productValidationError.set(!product);

    if (!product || this.form.invalid) {
      return;
    }

    const raw = this.form.getRawValue();
    const weightGrams = Number(raw.weightGrams);

    this.isSubmitting.set(true);
    this.submitError.set(null);

    const resolveProductId$ =
      product.id === EMPTY_PRODUCT_ID && product.externalId
        ? this.productService
            .importExternalProduct({
              externalId: product.externalId,
              source: product.source ?? 'OpenFoodFacts',
              name: product.name,
              category: product.category,
              calories: product.calories,
              proteinGrams: product.proteinGrams,
              fatGrams: product.fatGrams,
              carbsGrams: product.carbsGrams,
              micronutrients: product.micronutrients ?? null,
            })
            .pipe(map((imported) => imported.id))
        : of(product.id);

    if (this.isEditMode && this.data.entry) {
      const entryId = this.data.entry.id;
      const originalDate = this.data.entry.date;

      resolveProductId$
        .pipe(
          switchMap((productId) => {
            const updateDto: UpdateFoodDiaryEntryDto = {
              productId,
              date: raw.date,
              mealType: raw.mealType,
              weightGrams,
            };
            return this.foodDiaryService.updateEntry(entryId, updateDto);
          }),
          takeUntilDestroyed(this.destroyRef),
        )
        .subscribe({
          next: (updated) => {
            this.isSubmitting.set(false);
            const movedToAnotherDate = updated.date !== originalDate;
            const successMessage = movedToAnotherDate
              ? `Запис у щоденнику оновлено (перенесено на ${updated.date})`
              : 'Запис у щоденнику оновлено';
            this.notificationService.showSuccess(successMessage);
            this.dialogRef.close(updated);
          },
          error: (error: unknown) => {
            this.isSubmitting.set(false);
            this.submitError.set(extractApiError(error));
          },
        });
      return;
    }

    resolveProductId$
      .pipe(
        switchMap((productId) => {
          const createDto: CreateFoodDiaryEntryDto = {
            productId,
            date: raw.date,
            mealType: raw.mealType,
            weightGrams,
          };
          return this.foodDiaryService.createEntry(createDto);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (created) => {
          this.isSubmitting.set(false);
          this.notificationService.showSuccess('Страву додано до щоденника');
          this.dialogRef.close(created);
        },
        error: (error: unknown) => {
          this.isSubmitting.set(false);
          this.submitError.set(extractApiError(error));
        },
      });
  }

  private applySearchList(nextItems: Product[]): void {
    this.products.set(nextItems);
    const currentSelected = this.selectedProduct();
    if (currentSelected) {
      const currentKey = this.getProductKey(currentSelected);
      const matched = nextItems.find((item) => this.getProductKey(item) === currentKey);
      if (matched) {
        this.selectedProduct.set(matched);
      }
    }
  }

  private currentContext(): ModalSearchContext {
    return {
      term: this.searchControl.value.trim(),
      localOnly: this.localOnly(),
    };
  }
}
