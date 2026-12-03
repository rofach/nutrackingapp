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
  finalize,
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
  preselectedProduct?: Product;
}

interface ModalSearchContext {
  term: string;
  localOnly: boolean;
}

const MODAL_PAGE_SIZE = 10;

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
    this.isEditMode
      ? (this.data.entry?.productName ?? '')
      : (this.data.preselectedProduct?.name ?? ''),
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
  protected readonly allMergedProducts = signal<Product[]>([]);
  protected readonly localPage = signal<number>(1);
  protected readonly serverHasNextPage = signal<boolean>(false);
  protected readonly totalServerCount = signal<number>(0);
  protected readonly visibleLimit = signal<number>(MODAL_PAGE_SIZE);
  protected readonly isLoadingMore = signal<boolean>(false);
  protected readonly isSearching = signal<boolean>(true);
  protected readonly isExternalSearching = signal<boolean>(false);
  protected readonly externalRetryAttempt = signal<number>(1);
  protected readonly externalMaxAttempts = EXTERNAL_SEARCH_MAX_ATTEMPTS;
  protected readonly searchError = signal<string | null>(null);
  protected readonly externalSearchError = signal<string | null>(null);
  protected readonly selectedProduct = signal<Product | null>(
    this.isEditMode && this.data.entry
      ? buildFallbackProductFromEntry(this.data.entry)
      : (this.data.preselectedProduct ?? null),
  );
  protected readonly productValidationError = signal<boolean>(false);
  protected readonly isSubmitting = signal<boolean>(false);
  protected readonly submitError = signal<ApiErrorDto | null>(null);

  protected readonly hasSearchQuery = computed(() => this.searchQuery().trim().length > 0);
  protected readonly isDualSearchMode = computed(
    () => this.hasSearchQuery() && !this.localOnly(),
  );

  protected readonly products = computed(() => {
    if (this.isDualSearchMode()) {
      return this.allMergedProducts().slice(0, this.visibleLimit());
    }
    return this.localProducts();
  });

  protected readonly hasMoreProducts = computed(() => {
    if (this.isDualSearchMode()) {
      return this.allMergedProducts().length > this.visibleLimit();
    }
    return this.serverHasNextPage();
  });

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
          this.localPage.set(1);
          this.visibleLimit.set(MODAL_PAGE_SIZE);
        }),
        switchMap(({ term, localOnly }) => {
          if (term.length === 0 || localOnly) {
            return this.productService
              .getProductsPaged({ searchTerm: term, page: 1, pageSize: MODAL_PAGE_SIZE })
              .pipe(
                map((paged) => ({
                  items: paged.items,
                  hasNext: paged.hasNextPage,
                  total: paged.totalCount,
                })),
                catchError((error: unknown) => {
                  this.searchError.set(extractApiError(error).message);
                  return of<{ items: Product[]; hasNext: boolean; total: number } | null>(null);
                }),
              );
          }

          return this.productService.getProducts(term).pipe(
            map((items) => ({
              items,
              hasNext: false,
              total: items.length,
            })),
            catchError((error: unknown) => {
              this.searchError.set(extractApiError(error).message);
              return of<{ items: Product[]; hasNext: boolean; total: number } | null>(null);
            }),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((res) => {
        if (res !== null) {
          this.localProducts.set(res.items);
          this.serverHasNextPage.set(res.hasNext);
          this.totalServerCount.set(res.total);

          const merged =
            !this.localOnly() && this.hasSearchQuery()
              ? mergeUniqueProducts(res.items, this.latestExternalResults)
              : res.items;
          this.allMergedProducts.set(merged);
          this.syncSelectedProductFromList(merged);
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
          this.allMergedProducts.set(merged);
          this.syncSelectedProductFromList(merged);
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
      this.localSearchTrigger$.next(ctx);
      return;
    }
    this.localSearchTrigger$.next(ctx);
    this.externalSearchTrigger$.next(ctx);
  }

  protected loadMore(): void {
    if (this.isLoadingMore() || !this.hasMoreProducts()) {
      return;
    }

    if (this.isDualSearchMode()) {
      this.visibleLimit.update((limit) => limit + MODAL_PAGE_SIZE);
      return;
    }

    const nextPage = this.localPage() + 1;
    const term = this.searchControl.value.trim();
    this.isLoadingMore.set(true);

    this.productService
      .getProductsPaged({ searchTerm: term, page: nextPage, pageSize: MODAL_PAGE_SIZE })
      .pipe(
        finalize(() => this.isLoadingMore.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (paged) => {
          this.localPage.set(paged.page);
          this.serverHasNextPage.set(paged.hasNextPage);
          this.totalServerCount.set(paged.totalCount);
          const merged = mergeUniqueProducts(this.localProducts(), paged.items);
          this.localProducts.set(merged);
          this.allMergedProducts.set(merged);
          this.syncSelectedProductFromList(merged);
        },
        error: () => {
          // Global errorInterceptor displays toast.
        },
      });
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

  private syncSelectedProductFromList(nextItems: Product[]): void {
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
