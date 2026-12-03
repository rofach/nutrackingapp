import { ActivityLevel, Gender, NutritionGoal } from '../core/models/profile.models';

export interface CalculateNutritionGoalDto {
  gender: Gender;
  age: number;
  weightKg: number;
  heightCm: number;
  activityLevel: ActivityLevel;
  goal: NutritionGoal;
}

export interface NutritionGoalResultDto {
  bmr: number;
  tdee: number;
  targetCalories: number;
  proteinGrams: number;
  fatGrams: number;
  carbsGrams: number;
}
