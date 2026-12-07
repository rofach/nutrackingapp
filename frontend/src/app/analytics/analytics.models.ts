export type MetabolicStatus =
  | 'WithinNorm'
  | 'CriticalDeficit'
  | 'CalorieSurplus'
  | 'MicronutrientDeficit';

export type AnalyticsMealType = 'Breakfast' | 'Lunch' | 'Dinner' | 'Snack';

export type ReportMode = 'daily' | 'period';
export type PeriodPreset = '7d' | '30d' | 'custom';
export type WeightRangePreset = '7d' | '30d' | '90d' | 'period';

export interface CreateWeightEntryDto {
  weightKg: number;
  date?: string | null;
  note?: string | null;
}

export interface WeightEntryResponseDto {
  id: string;
  date: string;
  weightKg: number;
  note: string | null;
  createdAt: string;
}

export interface WeightDynamicsDto {
  startDate: string;
  endDate: string;
  entries: WeightEntryResponseDto[];
  totalEntries: number;
  startWeightKg: number | null;
  latestWeightKg: number | null;
  weightChangeKg: number | null;
  minWeightKg: number | null;
  maxWeightKg: number | null;
  averageWeightKg: number | null;
}

export interface NutritionPlanProgressDto {
  consumedCalories: number;
  targetCalories: number;
  calorieCompletionPercent: number | null;
  consumedProteinGrams: number;
  targetProteinGrams: number | null;
  proteinCompletionPercent: number | null;
  consumedFatGrams: number;
  targetFatGrams: number | null;
  fatCompletionPercent: number | null;
  consumedCarbsGrams: number;
  targetCarbsGrams: number | null;
  carbsCompletionPercent: number | null;
}

export interface MealCalorieBreakdownDto {
  mealType: AnalyticsMealType;
  calories: number;
  percentageOfTotal: number;
  entryCount: number;
}

export interface WaterBalanceSummaryDto {
  totalAmountMl: number;
  dailyGoalMl: number;
  averageDailyAmountMl: number;
  goalCompletionPercent: number;
  daysGoalMet: number;
  totalDays: number;
}

export interface MicronutrientItemCoverageDto {
  name: string;
  unit: string;
  averageDailyIntake: number;
  dailyReferenceIntake: number;
  coveragePercent: number;
}

export interface MicronutrientCoverageDto {
  daysWithMicronutrientData: number;
  items: MicronutrientItemCoverageDto[];
}

export interface MetabolicSafetyDto {
  status: MetabolicStatus;
  evaluatedDailyCalories: number;
  bmrCalories: number | null;
  criticalDeficitThresholdCalories: number | null;
  calorieSurplusThresholdCalories: number;
  blockWeightLossAdvice: boolean;
  warningMessage: string | null;
}

export interface DailyAnalyticsReportDto {
  date: string;
  nutrition: NutritionPlanProgressDto;
  mealBreakdown: MealCalorieBreakdownDto[];
  water: WaterBalanceSummaryDto;
  micronutrients: MicronutrientCoverageDto | null;
  metabolicSafety: MetabolicSafetyDto;
}

export interface PeriodAnalyticsReportDto {
  startDate: string;
  endDate: string;
  totalDays: number;
  loggedFoodDaysCount: number;
  nutrition: NutritionPlanProgressDto;
  averageDailyCalories: number;
  averageDailyProteinGrams: number;
  averageDailyFatGrams: number;
  averageDailyCarbsGrams: number;
  mealBreakdown: MealCalorieBreakdownDto[];
  water: WaterBalanceSummaryDto;
  micronutrients: MicronutrientCoverageDto | null;
  metabolicSafety: MetabolicSafetyDto;
}
