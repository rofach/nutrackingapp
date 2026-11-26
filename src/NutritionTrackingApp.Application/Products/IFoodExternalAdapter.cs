using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.DTOs.Recipes;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Application.Products;

public interface IFoodExternalAdapter
{
    Task<Result<IReadOnlyList<ExternalProductDto>>> SearchProductsAsync(
        string query,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<RecipeDto>>> SearchRecipesByIngredientsAsync(
        IReadOnlyList<string> ingredients,
        int limit = 10,
        CancellationToken cancellationToken = default);
}
