import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import {
  CalculateNutritionGoalDto,
  NutritionGoalResultDto,
} from './nutrition-goals.models';

@Service()
export class NutritionGoalsService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly calculateUrl = `${this.apiBaseUrl}/api/v1/nutrition-goals/calculate`;

  calculateGoals(dto: CalculateNutritionGoalDto): Observable<NutritionGoalResultDto> {
    return this.http.post<NutritionGoalResultDto>(this.calculateUrl, dto);
  }
}
