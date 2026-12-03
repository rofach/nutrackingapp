import { CalorieLimitStatus, MealType } from '../core/models/profile.models';

export interface CreateFoodDiaryEntryDto {
  productId: string;
  date: string;
  mealType: MealType;
  weightGrams: number;
}

export interface UpdateFoodDiaryEntryDto {
  productId: string;
  date: string;
  mealType: MealType;
  weightGrams: number;
}

export interface DuplicateMealDto {
  sourceDate: string;
  sourceMealType: MealType;
  targetDate: string;
  targetMealType?: MealType | null;
}

export interface FoodDiaryEntryResponseDto {
  id: string;
  productId: string;
  productName: string;
  date: string;
  mealType: MealType;
  weightGrams: number;
  calories: number;
  proteinGrams: number;
  fatGrams: number;
  carbsGrams: number;
}

export interface EvaluateCalorieLimitDto {
  consumedCalories: number;
  dailyLimitCalories: number;
  date?: string | null;
}

export interface CalorieLimitStatusDto {
  status: CalorieLimitStatus;
  consumedCalories: number;
  dailyLimitCalories: number;
  percentageUsed: number;
  exceededByCalories: number;
  alertSent?: boolean;
  alertMessage?: string | null;
}

export const MEAL_TYPE_ORDER: readonly MealType[] = [
  'Breakfast',
  'Lunch',
  'Dinner',
  'Snack',
];

export const MEAL_TYPE_ICONS: Record<MealType, string> = {
  Breakfast: 'bakery_dining',
  Lunch: 'lunch_dining',
  Dinner: 'dinner_dining',
  Snack: 'nutrition',
};
