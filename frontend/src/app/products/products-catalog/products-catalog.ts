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
import { NotificationService } from '../../core/services/notification.service';
import { CreateProductModal } from '../create-product-modal/create-product-modal';
import {
  EXTERNAL_SEARCH_MAX_ATTEMPTS,
  mergeUniqueProducts,
  ProductService,
} from '../product';
import { ProductCard } from '../product-card/product-card';
import { EMPTY_PRODUCT_ID, Product } from '../product.model';

interface SearchContext {
  term: string;
  localOnly: boolean;
  excludeRestricted: boolean;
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
  private pendingPrependProduct: Product | null = null;
  private activeExternalKey = '';
  private latestExternalForActiveKey: Product[] = [];

  protected readonly searchControl = new FormControl('', { nonNullable: true });
  protected readonly localProducts = signal<Product[]>([]);
  protected readonly products = signal<Product[]>([]);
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

  protected readonly selectedProduct = computed(() => {
    const key = this.selectedProductKey();
    if (!key) {
      return null;
    }
    return this.products().find((p) => this.getProductKey(p) === key) ?? null;
  });

  protected readonly hasSearchQuery = computed(() => this.currentQuery().length > 0);
  protected readonly hasTrimmedQuery = computed(() => this.currentQuery().trim().length > 0);

  constructor() {
    const debouncedSearch$ = this.searchControl.valueChanges.pipe(
      tap((raw) => this.currentQuery.set(raw)),
      map((raw) => raw.trim()),
      debounceTime(300),
      distinctUntilChanged(),
      map(
        (term): SearchContext => ({
          term,
          localOnly: this.localOnly(),
          excludeRestricted: this.excludeRestricted(),
        }),
      ),
    );

    const initialContext: SearchContext = {
      term: '',
      localOnly: this.localOnly(),
      excludeRestricted: this.excludeRestricted(),
    };

    const sharedTriggers$ = merge(of(initialContext), debouncedSearch$);

    merge(sharedTriggers$, this.localFetchTrigger$)
      .pipe(
        tap(() => {
          this.isLocalLoading.set(true);
          this.errorMessage.set(null);
        }),
        switchMap(({ term, excludeRestricted }) =>
          this.productService.getProducts(term, excludeRestricted).pipe(
            catchError((err: unknown) => {
              const apiError = extractApiError(err);
              this.errorMessage.set(
                apiError.code === 'NetworkError'
                  ? apiError.message
                  : apiError.message ||
                      'Не вдалося завантажити каталог продуктів. Перевірте, чи запущений бекенд API.',
              );
              return of<Product[] | null>(null);
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((localItems) => {
        if (localItems !== null) {
          let nextLocal = localItems;
          if (this.pendingPrependProduct) {
            const created = this.pendingPrependProduct;
            this.pendingPrependProduct = null;
            nextLocal = [created, ...localItems.filter((p) => p.id !== created.id)];
          }

          this.localProducts.set(nextLocal);
          const merged =
            !this.localOnly() && this.hasTrimmedQuery()
              ? mergeUniqueProducts(nextLocal, this.latestExternalForActiveKey)
              : nextLocal;
          this.applyProductsList(merged);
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
          this.applyProductsList(merged);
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

        this.localProducts.update((items) => [created, ...items.filter((p) => p.id !== created.id)]);
        this.products.update((items) => [created, ...items.filter((p) => p.id !== created.id)]);
        this.selectedProductKey.set(this.getProductKey(created));
      });
  }

  protected toggleLocalOnly(): void {
    this.localOnly.update((current) => !current);
    const ctx = this.currentContext();
    if (this.localOnly()) {
      this.latestExternalForActiveKey = [];
      this.externalErrorMessage.set(null);
      this.isExternalLoading.set(false);
      this.applyProductsList(this.localProducts());
      return;
    }
    this.externalFetchTrigger$.next(ctx);
  }

  protected toggleExcludeRestricted(): void {
    this.excludeRestricted.update((current) => !current);
    const ctx = this.currentContext();
    this.localFetchTrigger$.next(ctx);
    this.externalFetchTrigger$.next(ctx);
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
          };

          this.products.update((items) =>
            items.map((item) =>
              this.getProductKey(item) === originalKey ? mergedProduct : item,
            ),
          );

          if (mergedProduct.id && mergedProduct.id !== EMPTY_PRODUCT_ID) {
            this.localProducts.update((items) => [
              mergedProduct,
              ...items.filter((item) => item.id !== mergedProduct.id),
            ]);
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

  private applyProductsList(nextItems: Product[]): void {
    this.products.set(nextItems);
    const currentSelected = this.selectedProductKey();
    if (currentSelected && !nextItems.some((p) => this.getProductKey(p) === currentSelected)) {
      this.selectedProductKey.set(null);
    }
  }

  private currentContext(): SearchContext {
    return {
      term: this.searchControl.value.trim(),
      localOnly: this.localOnly(),
      excludeRestricted: this.excludeRestricted(),
    };
  }

  private buildContextKey(ctx: SearchContext): string {
    return `${ctx.term.toLowerCase()}|${ctx.excludeRestricted ? '1' : '0'}`;
  }

  private getImportKey(product: Product): string {
    return product.externalId ?? product.name;
  }
}
