namespace NutritionTrackingApp.Domain.Enums;

public enum ExternalFoodProviderMode
{
    SpoonacularWithFallback = 0,
    SpoonacularOnly = 1,
    OpenFoodFactsOnly = 2,
    OpenFoodFactsWithFallback = 3
}
