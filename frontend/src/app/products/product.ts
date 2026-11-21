import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import { Product } from './product.model';

@Service()
export class ProductService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly baseUrl = `${this.apiBaseUrl}/api/v1/products`;

  getProducts(searchTerm?: string): Observable<Product[]> {
    const trimmed = searchTerm?.trim() ?? '';
    let params = new HttpParams();

    if (trimmed.length > 0) {
      params = params.set('searchTerm', trimmed);
    }

    return this.http.get<Product[]>(this.baseUrl, { params });
  }
}
