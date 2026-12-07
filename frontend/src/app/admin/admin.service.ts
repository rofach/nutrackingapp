import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import { UserRole } from '../core/models/auth.models';
import {
  AdminOverviewDto,
  AdminUserSummaryDto,
  PagedAdminUsersDto,
  UpdateUserRoleDto,
} from './admin.models';

@Service()
export class AdminService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly baseUrl = `${this.apiBaseUrl}/api/v1/admin`;

  getOverview(): Observable<AdminOverviewDto> {
    return this.http.get<AdminOverviewDto>(`${this.baseUrl}/overview`);
  }

  getUsers(options: {
    search?: string;
    role?: UserRole | '';
    page?: number;
    pageSize?: number;
  }): Observable<PagedAdminUsersDto> {
    let params = new HttpParams()
      .set('page', String(options.page ?? 1))
      .set('pageSize', String(options.pageSize ?? 20));

    if (options.search?.trim()) {
      params = params.set('search', options.search.trim());
    }
    if (options.role) {
      params = params.set('role', options.role);
    }

    return this.http.get<PagedAdminUsersDto>(`${this.baseUrl}/users`, { params });
  }

  updateUserRole(userId: string, role: UserRole): Observable<AdminUserSummaryDto> {
    const body: UpdateUserRoleDto = { role };
    return this.http.patch<AdminUserSummaryDto>(`${this.baseUrl}/users/${userId}/role`, body);
  }

  deleteUser(userId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/users/${userId}`);
  }
}
