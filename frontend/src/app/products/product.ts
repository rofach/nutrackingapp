import { HttpClient, HttpContext, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable, retry, throwError, timer } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import { SKIP_GLOBAL_ERROR_TOAST, extractApiError } from '../core/interceptors/error.interceptor';
import {
  CreateProductRequest,
  EMPTY_PRODUCT_ID,
  ImportExternalProductRequest,
  PagedResult,
  Product,
} from './product.model';

export const EXTERNAL_SEARCH_RETRY_DELAYS_MS: readonly number[] = [1500, 2500, 4000];
export const EXTERNAL_SEARCH_MAX_ATTEMPTS = EXTERNAL_SEARCH_RETRY_DELAYS_MS.length + 1;

export function isTransientExternalSearchError(error: unknown): boolean {
  if (!(error instanceof HttpErrorResponse)) {
    return false;
  }

  if ([0, 429, 500, 502, 503, 504].includes(error.status)) {
    return true;
  }

  const apiError = extractApiError(error);
  return (
    apiError.code === 'ExternalApiUnavailable' ||
    apiError.code === 'ExternalApiTimeout' ||
    apiError.code === 'NetworkError'
  );
}

export function mergeUniqueProducts(
  localItems: readonly Product[],
  aggregatedItems: readonly Product[],
): Product[] {
  const merged: Product[] = [...localItems];
  const seenIds = new Set<string>();
  const seenExternalIds = new Set<string>();
  const seenNames = new Set<string>();

  for (const item of localItems) {
    if (item.id && item.id !== EMPTY_PRODUCT_ID) {
      seenIds.add(item.id.toLowerCase());
    }
    if (item.externalId?.trim()) {
      seenExternalIds.add(item.externalId.trim().toLowerCase());
    }
    seenNames.add(item.name.trim().toLowerCase());
  }

  for (const item of aggregatedItems) {
    const normalizedId = item.id && item.id !== EMPTY_PRODUCT_ID ? item.id.toLowerCase() : null;
    const normalizedExtId = item.externalId?.trim().toLowerCase() ?? null;
    const normalizedName = item.name.trim().toLowerCase();

    if (
      (normalizedId && seenIds.has(normalizedId)) ||
      (normalizedExtId && seenExternalIds.has(normalizedExtId)) ||
      seenNames.has(normalizedName)
    ) {
      continue;
    }

    merged.push(item);
    if (normalizedId) {
      seenIds.add(normalizedId);
    }
    if (normalizedExtId) {
      seenExternalIds.add(normalizedExtId);
    }
    seenNames.add(normalizedName);
  }

  return merged;
}

@Service()
export class ProductService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly baseUrl = `${this.apiBaseUrl}/api/v1/products`;

  getProducts(searchTerm?: string, excludeRestricted = false): Observable<Product[]> {
    const trimmed = searchTerm?.trim() ?? '';
    let params = new HttpParams();

    if (trimmed.length > 0) {
      params = params.set('searchTerm', trimmed);
    }

    if (excludeRestricted) {
      params = params.set('excludeRestricted', 'true');
    }

    return this.http.get<Product[]>(this.baseUrl, { params });
  }

  getProductsPaged(options?: {
    searchTerm?: string;
    excludeRestricted?: boolean;
    page?: number;
    pageSize?: number;
  }): Observable<PagedResult<Product>> {
    const trimmed = options?.searchTerm?.trim() ?? '';
    let params = new HttpParams()
      .set('page', String(options?.page ?? 1))
      .set('pageSize', String(options?.pageSize ?? 12));

    if (trimmed.length > 0) {
      params = params.set('searchTerm', trimmed);
    }

    if (options?.excludeRestricted) {
      params = params.set('excludeRestricted', 'true');
    }

    return this.http.get<PagedResult<Product>>(`${this.baseUrl}/paged`, { params });
  }

  searchProductsAggregated(
    query: string,
    excludeRestricted = false,
    options?: { skipGlobalErrorToast?: boolean },
  ): Observable<Product[]> {
    const trimmed = query.trim();
    let params = new HttpParams().set('query', trimmed);

    if (excludeRestricted) {
      params = params.set('excludeRestricted', 'true');
    }

    const context = options?.skipGlobalErrorToast
      ? new HttpContext().set(SKIP_GLOBAL_ERROR_TOAST, true)
      : undefined;

    return this.http.get<Product[]>(`${this.baseUrl}/search`, { params, context });
  }

  searchProductsExternalWithRetry(
    query: string,
    excludeRestricted = false,
    onRetryAttempt?: (attempt: number, maxAttempts: number) => void,
  ): Observable<Product[]> {
    return this.searchProductsAggregated(query, excludeRestricted, {
      skipGlobalErrorToast: true,
    }).pipe(
      retry({
        count: EXTERNAL_SEARCH_RETRY_DELAYS_MS.length,
        delay: (error, retryIndex) => {
          if (!isTransientExternalSearchError(error)) {
            return throwError(() => error);
          }

          const delayMs =
            EXTERNAL_SEARCH_RETRY_DELAYS_MS[retryIndex - 1] ??
            EXTERNAL_SEARCH_RETRY_DELAYS_MS[EXTERNAL_SEARCH_RETRY_DELAYS_MS.length - 1];
          onRetryAttempt?.(retryIndex + 1, EXTERNAL_SEARCH_MAX_ATTEMPTS);
          return timer(delayMs);
        },
      }),
    );
  }

  createProduct(dto: CreateProductRequest): Observable<Product> {
    return this.http.post<Product>(this.baseUrl, dto);
  }

  importExternalProduct(dto: ImportExternalProductRequest): Observable<Product> {
    return this.http.post<Product>(`${this.baseUrl}/import`, dto);
  }
}
