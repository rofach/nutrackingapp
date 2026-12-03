export type Gender = 'Male' | 'Female';

export type ActivityLevel =
  | 'Sedentary'
  | 'LightlyActive'
  | 'ModeratelyActive'
  | 'VeryActive'
  | 'ExtraActive';

export type NutritionGoal = 'WeightLoss' | 'Maintenance' | 'WeightGain';

export type DietaryRestriction =
  | 'Vegan'
  | 'Vegetarian'
  | 'GlutenFree'
  | 'LactoseFree'
  | 'NutAllergy'
  | 'EggAllergy'
  | 'SoyAllergy'
  | 'SeafoodAllergy';

export type MealType = 'Breakfast' | 'Lunch' | 'Dinner' | 'Snack';

export type CalorieLimitStatus = 'Normal' | 'Warning' | 'Exceeded';

export interface UserProfileDto {
  userId: string;
  email: string;
  displayName: string | null;
  role: 'User' | 'Moderator';
  age: number | null;
  gender: Gender | null;
  heightCm: number | null;
  weightKg: number | null;
  activityLevel: ActivityLevel | null;
  goal: NutritionGoal | null;
  dailyCalorieTarget: number;
  proteinGrams: number | null;
  fatGrams: number | null;
  carbsGrams: number | null;
  isDefaultCalorieTarget: boolean;
  dietaryRestrictions: DietaryRestriction[];
}

export interface UpdateUserProfileDto {
  displayName: string | null;
  age: number | null;
  gender: Gender | null;
  heightCm: number | null;
  weightKg: number | null;
  activityLevel: ActivityLevel | null;
  goal: NutritionGoal | null;
  dietaryRestrictions?: DietaryRestriction[] | null;
}

export interface UpdateDietaryRestrictionsDto {
  dietaryRestrictions: DietaryRestriction[];
}

export const DIETARY_RESTRICTION_LABELS: Record<DietaryRestriction, string> = {
  Vegan: 'Веганство',
  Vegetarian: 'Вегетаріанство',
  GlutenFree: 'Без глютену',
  LactoseFree: 'Без лактози',
  NutAllergy: 'Алергія на горіхи',
  EggAllergy: 'Алергія на яйця',
  SoyAllergy: 'Алергія на сою',
  SeafoodAllergy: 'Алергія на морепродукти',
};

export const MEAL_TYPE_LABELS: Record<MealType, string> = {
  Breakfast: 'Сніданок',
  Lunch: 'Обід',
  Dinner: 'Вечеря',
  Snack: 'Перекус',
};
