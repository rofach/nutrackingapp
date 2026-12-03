import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import {
  CreateWaterIntakeEntryDto,
  DailyWaterProgressDto,
  WaterIntakeEntryResponseDto,
} from './water-tracking.models';

@Service()
export class WaterTrackingService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly baseUrl = `${this.apiBaseUrl}/api/v1/water-tracking`;

  getDailyProgress(date: string, dailyGoalMl = 2000): Observable<DailyWaterProgressDto> {
    const params = new HttpParams()
      .set('date', date)
      .set('dailyGoalMl', dailyGoalMl.toString());

    return this.http.get<DailyWaterProgressDto>(`${this.baseUrl}/progress`, { params });
  }

  createEntry(dto: CreateWaterIntakeEntryDto): Observable<WaterIntakeEntryResponseDto> {
    return this.http.post<WaterIntakeEntryResponseDto>(`${this.baseUrl}/entries`, dto);
  }

  deleteEntry(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/entries/${encodeURIComponent(id)}`);
  }
}
