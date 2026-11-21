import { DecimalPipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import {
  catchError,
  debounceTime,
  distinctUntilChanged,
  map,
  merge,
  of,
  Subject,
  switchMap,
  tap,
} from 'rxjs';
import { Product } from '../product.model';
import { ProductService } from '../product';
import { ProductCard } from '../product-card/product-card';

@Component({
  imports: [
    DecimalPipe,
    ReactiveFormsModule,
    MatButtonModule,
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
  private readonly destroyRef = inject(DestroyRef);
  private readonly reloadTrigger$ = new Subject<string>();

  protected readonly searchControl = new FormControl('', { nonNullable: true });
  protected readonly products = signal<Product[]>([]);
  protected readonly isLoading = signal<boolean>(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly selectedProductId = signal<string | null>(null);
  protected readonly currentQuery = signal<string>('');

  protected readonly selectedProduct = computed(() => {
    const id = this.selectedProductId();
    if (!id) {
      return null;
    }
    return this.products().find((p) => p.id === id) ?? null;
  });

  protected readonly hasSearchQuery = computed(
    () => this.currentQuery().trim().length > 0,
  );

  constructor() {
    const debouncedSearch$ = this.searchControl.valueChanges.pipe(
      tap((raw) => this.currentQuery.set(raw)),
      map((raw) => raw.trim()),
      debounceTime(300),
      distinctUntilChanged(),
    );

    merge(of(''), debouncedSearch$, this.reloadTrigger$)
      .pipe(
        tap(() => {
          this.isLoading.set(true);
          this.errorMessage.set(null);
        }),
        switchMap((term) =>
          this.productService.getProducts(term).pipe(
            catchError(() => {
              this.errorMessage.set(
                'Не вдалося завантажити каталог продуктів. Перевірте, чи запущений бекенд API.',
              );
              return of<Product[] | null>(null);
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((items) => {
        if (items !== null) {
          this.products.set(items);
          const currentSelected = this.selectedProductId();
          if (currentSelected && !items.some((p) => p.id === currentSelected)) {
            this.selectedProductId.set(null);
          }
        }
        this.isLoading.set(false);
      });
  }

  protected onSelectProduct(product: Product): void {
    this.selectedProductId.update((current) =>
      current === product.id ? null : product.id,
    );
  }

  protected clearSearch(): void {
    this.searchControl.setValue('');
  }

  protected retry(): void {
    this.reloadTrigger$.next(this.searchControl.value.trim());
  }
}
