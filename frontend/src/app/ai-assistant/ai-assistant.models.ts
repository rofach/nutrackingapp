import { MetabolicStatus } from '../analytics/analytics.models';
import { DietaryRestriction, NutritionGoal } from '../core/models/profile.models';

export type AiChatRole = 'user' | 'assistant';

export interface AiChatHistoryItemDto {
  role: AiChatRole;
  content: string;
}

export interface AiChatRequestDto {
  message: string;
  history?: AiChatHistoryItemDto[] | null;
  includeUserContext?: boolean;
  contextDays?: number;
}

export interface AiNutritionContextSummaryDto {
  provider: string;
  contextDays: number;
  goal: NutritionGoal | null;
  dailyCalorieTarget: number;
  averageDailyCalories: number;
  bmrCalories: number | null;
  metabolicStatus: MetabolicStatus;
  weightLossAdviceBlocked: boolean;
  warningMessage: string | null;
  latestWeightKg: number | null;
  weightChangeKg: number | null;
  dietaryRestrictions: DietaryRestriction[];
}

export interface AiChatResponseDto {
  reply: string;
  provider: string;
  generatedAtUtc: string;
  metabolicStatus: MetabolicStatus;
  weightLossAdviceBlocked: boolean;
  promptInjectionDetected: boolean;
  warningMessage: string | null;
  context: AiNutritionContextSummaryDto;
}

export interface ChatMessageViewModel {
  id: string;
  role: AiChatRole;
  content: string;
  timestamp: string;
  provider?: string;
  weightLossAdviceBlocked?: boolean;
  promptInjectionDetected?: boolean;
  warningMessage?: string | null;
}
