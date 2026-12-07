import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import {
  CreateWeightEntryDto,
  DailyAnalyticsReportDto,
  PeriodAnalyticsReportDto,
  WeightDynamicsDto,
  WeightEntryResponseDto,
} from './analytics.models';

@Service()
export class AnalyticsService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly baseUrl = `${this.apiBaseUrl}/api/v1/analytics`;

  getDailyReport(date: string, dailyWaterGoalMl = 2000): Observable<DailyAnalyticsReportDto> {
    const params = new HttpParams()
      .set('date', date)
      .set('dailyWaterGoalMl', dailyWaterGoalMl.toString());

    return this.http.get<DailyAnalyticsReportDto>(`${this.baseUrl}/reports/daily`, { params });
  }

  getPeriodReport(
    startDate: string,
    endDate: string,
    dailyWaterGoalMl = 2000,
  ): Observable<PeriodAnalyticsReportDto> {
    const params = new HttpParams()
      .set('startDate', startDate)
      .set('endDate', endDate)
      .set('dailyWaterGoalMl', dailyWaterGoalMl.toString());

    return this.http.get<PeriodAnalyticsReportDto>(`${this.baseUrl}/reports/period`, { params });
  }

  getWeightDynamics(startDate: string, endDate: string): Observable<WeightDynamicsDto> {
    const params = new HttpParams().set('startDate', startDate).set('endDate', endDate);

    return this.http.get<WeightDynamicsDto>(`${this.baseUrl}/weight`, { params });
  }

  createWeightEntry(dto: CreateWeightEntryDto): Observable<WeightEntryResponseDto> {
    return this.http.post<WeightEntryResponseDto>(`${this.baseUrl}/weight`, dto);
  }

  deleteWeightEntry(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/weight/${encodeURIComponent(id)}`);
  }
}
