using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.DTOs.Recipes;

public record RecipeDto(
    string ExternalId,
    string Title,
    string? ImageUrl,
    IReadOnlyList<string> UsedIngredients,
    IReadOnlyList<string> MissedIngredients,
    ProductSource Source = ProductSource.Spoonacular
);

public record SearchRecipesByIngredientsQueryDto(
    string Ingredients,
    int Limit = 10
);
