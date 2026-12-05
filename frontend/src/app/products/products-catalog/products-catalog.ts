import { DecimalPipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import {
  catchError,
  debounceTime,
  distinctUntilChanged,
  finalize,
  map,
  merge,
  of,
  Subject,
  switchMap,
  tap,
} from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { MealType } from '../../core/models/profile.models';
import { NotificationService } from '../../core/services/notification.service';
import {
  DiaryEntryModal,
  DiaryEntryModalData,
} from '../../food-diary/diary-entry-modal/diary-entry-modal';
import { FoodDiaryEntryResponseDto } from '../../food-diary/food-diary.models';
import { CreateProductModal } from '../create-product-modal/create-product-modal';
import {
  EXTERNAL_SEARCH_MAX_ATTEMPTS,
  mergeUniqueProducts,
  ProductService,
} from '../product';
import { ProductCard } from '../product-card/product-card';
import {
  ProductDetailsModal,
  ProductDetailsModalData,
  ProductDetailsModalResult,
} from '../product-details-modal/product-details-modal';
import { EMPTY_PRODUCT_ID, PagedResult, Product } from '../product.model';

interface SearchContext {
  term: string;
  localOnly: boolean;
  excludeRestricted: boolean;
  page: number;
  pageSize: number;
}

type PageToken = number | 'ellipsis';

function getLocalTodayIso(): string {
  const now = new Date();
  const year = now.getFullYear();
  const month = String(now.getMonth() + 1).padStart(2, '0');
  const day = String(now.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

function getDefaultMealTypeForNow(): MealType {
  const hour = new Date().getHours();
  if (hour < 11) {
    return 'Breakfast';
  }
  if (hour < 16) {
    return 'Lunch';
  }
  if (hour < 21) {
    return 'Dinner';
  }
  return 'Snack';
}

function buildPageTokens(current: number, total: number): PageToken[] {
  if (total <= 7) {
    return Array.from({ length: total }, (_, idx) => idx + 1);
  }

  const tokens: PageToken[] = [1];
  const start = Math.max(2, current - 1);
  const end = Math.min(total - 1, current + 1);

  if (start > 2) {
    tokens.push('ellipsis');
  }

  for (let p = start; p <= end; p++) {
    tokens.push(p);
  }

  if (end < total - 1) {
    tokens.push('ellipsis');
  }

  tokens.push(total);
  return tokens;
}

@Component({
  imports: [
    DecimalPipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatProgressBarModule,
    MatProgressSpinnerModule,
    ProductCard,
  ],
  selector: 'app-products-catalog',
  styleUrl: './products-catalog.scss',
  templateUrl: './products-catalog.html',
})
export class ProductsCatalog {
  private readonly productService = inject(ProductService);
  private readonly dialog = inject(MatDialog);
  private readonly notificationService = inject(NotificationService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly localFetchTrigger$ = new Subject<SearchContext>();
  private readonly externalFetchTrigger$ = new Subject<SearchContext>();
  private activeExternalKey = '';
  private latestExternalForActiveKey: Product[] = [];

  protected readonly pageSizeOptions: readonly number[] = [12, 24, 48];

  protected readonly searchControl = new FormControl('', { nonNullable: true });
  protected readonly localProducts = signal<Product[]>([]);
  protected readonly allMergedProducts = signal<Product[]>([]);
  protected readonly currentPage = signal<number>(1);
  protected readonly pageSize = signal<number>(12);
  protected readonly serverTotalCount = signal<number>(0);
  protected readonly serverTotalPages = signal<number>(0);
  protected readonly isLocalLoading = signal<boolean>(true);
  protected readonly isExternalLoading = signal<boolean>(false);
  protected readonly externalRetryAttempt = signal<number>(1);
  protected readonly externalMaxAttempts = EXTERNAL_SEARCH_MAX_ATTEMPTS;
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly externalErrorMessage = signal<string | null>(null);
  protected readonly selectedProductKey = signal<string | null>(null);
  protected readonly currentQuery = signal<string>('');
  protected readonly localOnly = signal<boolean>(false);
  protected readonly excludeRestricted = signal<boolean>(false);
  protected readonly importingKeys = signal<Set<string>>(new Set());

  protected readonly isLoading = computed(
    () => this.isLocalLoading() || this.isExternalLoading(),
  );

  protected readonly hasSearchQuery = computed(() => this.currentQuery().length > 0);
  protected readonly hasTrimmedQuery = computed(() => this.currentQuery().trim().length > 0);
  protected readonly isDualSourceMode = computed(
    () => this.hasTrimmedQuery() && !this.localOnly(),
  );

  protected readonly products = computed<Product[]>(() => {
    if (this.isDualSourceMode()) {
      const size = this.pageSize();
      const page = this.currentPage();
      const start = (page - 1) * size;
      return this.allMergedProducts().slice(start, start + size);
    }
    return this.localProducts();
  });

  protected readonly totalCount = computed<number>(() =>
    this.isDualSourceMode() ? this.allMergedProducts().length : this.serverTotalCount(),
  );

  protected readonly totalPages = computed<number>(() => {
    if (this.isDualSourceMode()) {
      const total = this.allMergedProducts().length;
      return total === 0 ? 0 : Math.ceil(total / this.pageSize());
    }
    return this.serverTotalPages();
  });

  protected readonly hasPreviousPage = computed<boolean>(
    () => this.currentPage() > 1 && this.totalCount() > 0,
  );

  protected readonly hasNextPage = computed<boolean>(
    () => this.currentPage() < this.totalPages(),
  );

  protected readonly pageTokens = computed<PageToken[]>(() =>
    buildPageTokens(this.currentPage(), this.totalPages()),
  );

  protected readonly displayRange = computed<{ start: number; end: number }>(() => {
    const total = this.totalCount();
    const visibleCount = this.products().length;
    if (total === 0 || visibleCount === 0) {
      return { start: 0, end: 0 };
    }
    const start = (this.currentPage() - 1) * this.pageSize() + 1;
    const end = Math.min(total, start + visibleCount - 1);
    return { start, end };
  });

  protected readonly selectedProduct = computed(() => {
    const key = this.selectedProductKey();
    if (!key) {
      return null;
    }
    return (
      this.products().find((p) => this.getProductKey(p) === key) ??
      this.allMergedProducts().find((p) => this.getProductKey(p) === key) ??
      null
    );
  });

  constructor() {
    const debouncedSearch$ = this.searchControl.valueChanges.pipe(
      tap((raw) => this.currentQuery.set(raw)),
      map((raw) => raw.trim()),
      debounceTime(300),
      distinctUntilChanged(),
      tap(() => this.currentPage.set(1)),
      map(
        (term): SearchContext => ({
          term,
          localOnly: this.localOnly(),
          excludeRestricted: this.excludeRestricted(),
          page: 1,
          pageSize: this.pageSize(),
        }),
      ),
    );

    const initialContext: SearchContext = {
      term: '',
      localOnly: this.localOnly(),
      excludeRestricted: this.excludeRestricted(),
      page: 1,
      pageSize: this.pageSize(),
    };

    const sharedTriggers$ = merge(of(initialContext), debouncedSearch$);

    merge(sharedTriggers$, this.localFetchTrigger$)
      .pipe(
        tap(() => {
          this.isLocalLoading.set(true);
          this.errorMessage.set(null);
        }),
        switchMap((ctx) => {
          if (ctx.term.length === 0 || ctx.localOnly) {
            return this.productService
              .getProductsPaged({
                searchTerm: ctx.term,
                excludeRestricted: ctx.excludeRestricted,
                page: ctx.page,
                pageSize: ctx.pageSize,
              })
              .pipe(
                map((paged) => ({ kind: 'paged' as const, paged })),
                catchError((err: unknown) => {
                  this.handleLocalLoadError(err);
                  return of<null>(null);
                }),
              );
          }

          return this.productService.getProducts(ctx.term, ctx.excludeRestricted).pipe(
            map((items) => ({ kind: 'full' as const, items })),
            catchError((err: unknown) => {
              this.handleLocalLoadError(err);
              return of<null>(null);
            }),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result !== null) {
          if (result.kind === 'paged') {
            this.applyPagedLocalResult(result.paged);
          } else {
            this.localProducts.set(result.items);
            const merged = mergeUniqueProducts(result.items, this.latestExternalForActiveKey);
            this.allMergedProducts.set(merged);
            this.syncSelectionInCurrentList();
          }
        }
        this.isLocalLoading.set(false);
      });

    merge(sharedTriggers$, this.externalFetchTrigger$)
      .pipe(
        tap((ctx) => {
          const nextKey = this.buildContextKey(ctx);
          if (nextKey !== this.activeExternalKey) {
            this.activeExternalKey = nextKey;
            this.latestExternalForActiveKey = [];
          }

          this.externalErrorMessage.set(null);
          this.externalRetryAttempt.set(1);

          if (ctx.localOnly || ctx.term.length === 0) {
            this.isExternalLoading.set(false);
          } else {
            this.isExternalLoading.set(true);
          }
        }),
        switchMap((ctx) => {
          if (ctx.localOnly || ctx.term.length === 0) {
            return of<{ key: string; items: Product[] } | null>(null);
          }

          const key = this.buildContextKey(ctx);
          return this.productService
            .searchProductsExternalWithRetry(ctx.term, ctx.excludeRestricted, (attempt) => {
              this.externalRetryAttempt.set(attempt);
            })
            .pipe(
              map((items) => ({ key, items })),
              catchError((err: unknown) => {
                const apiError = extractApiError(err);
                this.externalErrorMessage.set(
                  apiError.code === 'ExternalApiUnavailable' ||
                    apiError.code === 'ExternalApiTimeout' ||
                    apiError.code === 'HTTP_503'
                    ? `Зовнішній сервіс продуктів (OpenFoodFacts / Spoonacular) не відповів після ${this.externalMaxAttempts} спроб.`
                    : apiError.message ||
                        'Не вдалося завантажити результати із зовнішніх сервісів.',
                );
                return of<{ key: string; items: Product[] } | null>(null);
              }),
            );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result && result.key === this.activeExternalKey && !this.localOnly()) {
          this.latestExternalForActiveKey = result.items;
          const merged = mergeUniqueProducts(this.localProducts(), result.items);
          this.allMergedProducts.set(merged);
          this.syncSelectionInCurrentList();
        }
        this.isExternalLoading.set(false);
      });
  }

  protected getProductKey(product: Product): string {
    if (product.id && product.id !== EMPTY_PRODUCT_ID) {
      return product.id;
    }
    return product.externalId ? `ext:${product.externalId}` : `name:${product.name}`;
  }

  protected isImporting(product: Product): boolean {
    const key = this.getImportKey(product);
    return this.importingKeys().has(key);
  }

  protected openCreateProductModal(): void {
    const dialogRef = this.dialog.open<CreateProductModal, undefined, Product | undefined>(
      CreateProductModal,
      {
        width: '560px',
        maxWidth: '95vw',
        autoFocus: 'first-eligible',
      },
    );

    dialogRef
      .afterClosed()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((created) => {
        if (!created) {
          return;
        }

        this.notificationService.showSuccess('Продукт додано до каталогу');
        this.errorMessage.set(null);
        this.currentPage.set(1);

        this.localProducts.update((items) =>
          [created, ...items.filter((p) => p.id !== created.id)].slice(0, this.pageSize()),
        );
        this.serverTotalCount.update((count) => count + 1);
        this.serverTotalPages.set(Math.ceil(this.serverTotalCount() / this.pageSize()));
        this.allMergedProducts.update((items) => [
          created,
          ...items.filter((p) => p.id !== created.id),
        ]);
        this.selectedProductKey.set(this.getProductKey(created));
      });
  }

  protected openProductDetailsModal(product: Product): void {
    const dialogRef = this.dialog.open<
      ProductDetailsModal,
      ProductDetailsModalData,
      ProductDetailsModalResult | undefined
    >(ProductDetailsModal, {
      width: '620px',
      maxWidth: '95vw',
      autoFocus: 'first-eligible',
      data: { product },
    });

    dialogRef
      .afterClosed()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => {
        if (!result) {
          return;
        }
        if (result.action === 'addToDiary') {
          this.openAddToDiaryModal(result.product);
        } else if (result.action === 'import') {
          this.onImportProduct(result.product);
        }
      });
  }

  protected openAddToDiaryModal(product: Product): void {
    this.dialog.open<DiaryEntryModal, DiaryEntryModalData, FoodDiaryEntryResponseDto | undefined>(
      DiaryEntryModal,
      {
        width: '560px',
        maxWidth: '95vw',
        autoFocus: 'first-eligible',
        data: {
          mode: 'create',
          date: getLocalTodayIso(),
          mealType: getDefaultMealTypeForNow(),
          preselectedProduct: product,
        },
      },
    );
  }

  protected toggleLocalOnly(): void {
    this.localOnly.update((current) => !current);
    this.currentPage.set(1);
    const ctx = this.currentContext();

    if (this.localOnly()) {
      this.latestExternalForActiveKey = [];
      this.externalErrorMessage.set(null);
      this.isExternalLoading.set(false);
      this.localFetchTrigger$.next(ctx);
      return;
    }

    this.localFetchTrigger$.next(ctx);
    this.externalFetchTrigger$.next(ctx);
  }

  protected toggleExcludeRestricted(): void {
    this.excludeRestricted.update((current) => !current);
    this.currentPage.set(1);
    const ctx = this.currentContext();
    this.localFetchTrigger$.next(ctx);
    this.externalFetchTrigger$.next(ctx);
  }

  protected goToPage(page: number): void {
    const total = this.totalPages();
    if (page < 1 || page > total || page === this.currentPage()) {
      return;
    }

    this.currentPage.set(page);
    this.selectedProductKey.set(null);

    if (!this.isDualSourceMode()) {
      this.localFetchTrigger$.next(this.currentContext());
    }
  }

  protected onPageSizeChange(event: Event): void {
    const select = event.target as HTMLSelectElement;
    const nextSize = Number(select.value);
    if (!Number.isFinite(nextSize) || nextSize < 1 || nextSize === this.pageSize()) {
      return;
    }

    this.pageSize.set(nextSize);
    this.currentPage.set(1);

    if (!this.isDualSourceMode()) {
      this.localFetchTrigger$.next(this.currentContext());
    }
  }

  protected onSelectProduct(product: Product): void {
    const key = this.getProductKey(product);
    this.selectedProductKey.update((current) => (current === key ? null : key));
  }

  protected onImportProduct(product: Product): void {
    if (!product.externalId) {
      return;
    }

    const importKey = this.getImportKey(product);
    if (this.importingKeys().has(importKey)) {
      return;
    }

    this.importingKeys.update((set) => {
      const next = new Set(set);
      next.add(importKey);
      return next;
    });

    const originalKey = this.getProductKey(product);

    this.productService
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
        restrictedFor: product.restrictedFor ?? null,
        brand: product.brand ?? null,
        ingredientsText: product.ingredientsText ?? null,
        allergens: product.allergens ?? null,
        traces: product.traces ?? null,
        imageUrl: product.imageUrl ?? null,
      })
      .pipe(
        finalize(() => {
          this.importingKeys.update((set) => {
            const next = new Set(set);
            next.delete(importKey);
            return next;
          });
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (imported) => {
          const mergedProduct: Product = {
            ...imported,
            isRestricted: imported.isRestricted ?? product.isRestricted,
            matchedRestrictions: imported.matchedRestrictions ?? product.matchedRestrictions,
            restrictedFor: imported.restrictedFor ?? product.restrictedFor,
            brand: imported.brand ?? product.brand,
            ingredientsText: imported.ingredientsText ?? product.ingredientsText,
            allergens: imported.allergens ?? product.allergens,
            traces: imported.traces ?? product.traces,
            imageUrl: imported.imageUrl ?? product.imageUrl,
          };

          this.allMergedProducts.update((items) =>
            items.map((item) =>
              this.getProductKey(item) === originalKey ? mergedProduct : item,
            ),
          );

          if (mergedProduct.id && mergedProduct.id !== EMPTY_PRODUCT_ID) {
            this.localProducts.update((items) => {
              const replaced = items.map((item) =>
                this.getProductKey(item) === originalKey ? mergedProduct : item,
              );
              return replaced.some((item) => item.id === mergedProduct.id)
                ? replaced
                : [mergedProduct, ...replaced];
            });
          }

          if (this.selectedProductKey() === originalKey) {
            this.selectedProductKey.set(this.getProductKey(mergedProduct));
          }

          this.notificationService.showSuccess('Продукт імпортовано до каталогу');
        },
        error: () => {
          // Global errorInterceptor displays the API error toast.
        },
      });
  }

  protected clearSearch(): void {
    this.searchControl.setValue('');
  }

  protected retryLocalSearch(): void {
    const ctx = this.currentContext();
    this.localFetchTrigger$.next(ctx);
    if (!ctx.localOnly && ctx.term.length > 0) {
      this.externalFetchTrigger$.next(ctx);
    }
  }

  protected retryExternalSearch(): void {
    const ctx = this.currentContext();
    if (!ctx.localOnly && ctx.term.length > 0) {
      this.externalFetchTrigger$.next(ctx);
    }
  }

  private applyPagedLocalResult(paged: PagedResult<Product>): void {
    this.localProducts.set(paged.items);
    this.allMergedProducts.set(paged.items);
    this.serverTotalCount.set(paged.totalCount);
    this.serverTotalPages.set(paged.totalPages);
    this.currentPage.set(paged.page);
    this.syncSelectionInCurrentList();
  }

  private handleLocalLoadError(err: unknown): void {
    const apiError = extractApiError(err);
    this.errorMessage.set(
      apiError.code === 'NetworkError'
        ? apiError.message
        : apiError.message ||
            'Не вдалося завантажити каталог продуктів. Перевірте, чи запущений бекенд API.',
    );
  }

  private syncSelectionInCurrentList(): void {
    const currentSelected = this.selectedProductKey();
    if (
      currentSelected &&
      !this.products().some((p) => this.getProductKey(p) === currentSelected) &&
      !this.allMergedProducts().some((p) => this.getProductKey(p) === currentSelected)
    ) {
      this.selectedProductKey.set(null);
    }
  }

  private currentContext(): SearchContext {
    return {
      term: this.searchControl.value.trim(),
      localOnly: this.localOnly(),
      excludeRestricted: this.excludeRestricted(),
      page: this.currentPage(),
      pageSize: this.pageSize(),
    };
  }

  private buildContextKey(ctx: SearchContext): string {
    return `${ctx.term.toLowerCase()}|${ctx.excludeRestricted ? '1' : '0'}`;
  }

  private getImportKey(product: Product): string {
    return product.externalId ?? product.name;
  }
}
