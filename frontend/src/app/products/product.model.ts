import { DietaryRestriction } from '../core/models/profile.models';

export const EMPTY_PRODUCT_ID = '00000000-0000-0000-0000-000000000000';

export type ProductSource = 'Local' | 'Spoonacular' | 'OpenFoodFacts';

export interface ProductMicronutrients {
  vitaminAMcg?: number | null;
  vitaminCMg?: number | null;
  vitaminDMcg?: number | null;
  vitaminB12Mcg?: number | null;
  calciumMg?: number | null;
  ironMg?: number | null;
  potassiumMg?: number | null;
  sodiumMg?: number | null;
}

export interface Product {
  id: string;
  name: string;
  category: string | null;
  calories: number;
  proteinGrams: number;
  fatGrams: number;
  carbsGrams: number;
  externalId?: string | null;
  source?: ProductSource;
  micronutrients?: ProductMicronutrients | null;
  createdByUserId?: string | null;
  isRestricted?: boolean;
  matchedRestrictions?: DietaryRestriction[] | null;
  restrictedFor?: DietaryRestriction[] | null;
  brand?: string | null;
  ingredientsText?: string | null;
  allergens?: string[] | null;
  traces?: string[] | null;
  imageUrl?: string | null;
}

export interface CreateProductRequest {
  name: string;
  category: string | null;
  calories: number;
  proteinGrams: number;
  fatGrams: number;
  carbsGrams: number;
  restrictedFor?: DietaryRestriction[] | null;
}

export interface ImportExternalProductRequest {
  externalId: string;
  source: ProductSource;
  name: string;
  category: string | null;
  calories: number;
  proteinGrams: number;
  fatGrams: number;
  carbsGrams: number;
  micronutrients?: ProductMicronutrients | null;
  restrictedFor?: DietaryRestriction[] | null;
  brand?: string | null;
  ingredientsText?: string | null;
  allergens?: string[] | null;
  traces?: string[] | null;
  imageUrl?: string | null;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
}
