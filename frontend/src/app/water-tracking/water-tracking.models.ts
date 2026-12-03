export type WaterPreset = 'Glass250Ml' | 'Bottle500Ml';

export interface CreateWaterIntakeEntryDto {
  amountMl?: number | null;
  date?: string | null;
  consumedAt?: string | null;
  preset?: WaterPreset | null;
}

export interface WaterIntakeEntryResponseDto {
  id: string;
  amountMl: number;
  date: string;
  consumedAt: string;
}

export interface DailyWaterProgressDto {
  date: string;
  entries: WaterIntakeEntryResponseDto[];
  totalAmountMl: number;
  dailyGoalMl: number;
  progressPercent: number;
  remainingMl: number;
}
