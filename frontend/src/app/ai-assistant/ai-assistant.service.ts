import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import {
  AiChatRequestDto,
  AiChatResponseDto,
  AiNutritionContextSummaryDto,
} from './ai-assistant.models';

@Service()
export class AiAssistantService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly baseUrl = `${this.apiBaseUrl}/api/v1/ai`;

  getContext(contextDays = 7): Observable<AiNutritionContextSummaryDto> {
    const params = new HttpParams().set('contextDays', contextDays.toString());
    return this.http.get<AiNutritionContextSummaryDto>(`${this.baseUrl}/context`, { params });
  }

  sendMessage(dto: AiChatRequestDto): Observable<AiChatResponseDto> {
    return this.http.post<AiChatResponseDto>(`${this.baseUrl}/chat`, dto);
  }
}
