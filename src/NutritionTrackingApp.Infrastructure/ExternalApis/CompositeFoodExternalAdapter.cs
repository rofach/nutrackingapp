using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.DTOs.Recipes;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Products;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Infrastructure.ExternalApis;

public class CompositeFoodExternalAdapter : IFoodExternalAdapter
{
    private readonly SpoonacularApiAdapter _spoonacular;
    private readonly OpenFoodFactsAdapter _openFoodFacts;
    private readonly ExternalFoodApiOptions _options;

    public CompositeFoodExternalAdapter(
        SpoonacularApiAdapter spoonacular,
        OpenFoodFactsAdapter openFoodFacts,
        ExternalFoodApiOptions options)
    {
        _spoonacular = spoonacular;
        _openFoodFacts = openFoodFacts;
        _options = options;
    }

    public async Task<Result<IReadOnlyList<ExternalProductDto>>> SearchProductsAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        return _options.ProviderMode switch
        {
            ExternalFoodProviderMode.SpoonacularOnly =>
                await _spoonacular.SearchProductsAsync(query, cancellationToken),

            ExternalFoodProviderMode.OpenFoodFactsOnly =>
                await _openFoodFacts.SearchProductsAsync(query, cancellationToken),

            ExternalFoodProviderMode.OpenFoodFactsWithFallback =>
                await SearchWithFallbackAsync(_openFoodFacts, _spoonacular, query, cancellationToken),

            _ => await SearchWithFallbackAsync(_spoonacular, _openFoodFacts, query, cancellationToken)
        };
    }

    public async Task<Result<IReadOnlyList<RecipeDto>>> SearchRecipesByIngredientsAsync(
        IReadOnlyList<string> ingredients,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        return _options.ProviderMode switch
        {
            ExternalFoodProviderMode.OpenFoodFactsOnly =>
                await _openFoodFacts.SearchRecipesByIngredientsAsync(ingredients, limit, cancellationToken),

            _ => await _spoonacular.SearchRecipesByIngredientsAsync(ingredients, limit, cancellationToken)
        };
    }

    private static async Task<Result<IReadOnlyList<ExternalProductDto>>> SearchWithFallbackAsync(
        IFoodExternalAdapter primary,
        IFoodExternalAdapter fallback,
        string query,
        CancellationToken cancellationToken)
    {
        var primaryResult = await primary.SearchProductsAsync(query, cancellationToken);
        if (primaryResult.IsSuccess && primaryResult.Value.Count > 0)
            return primaryResult;

        var fallbackResult = await fallback.SearchProductsAsync(query, cancellationToken);
        if (fallbackResult.IsSuccess)
            return fallbackResult;

        return primaryResult.IsSuccess ? primaryResult : fallbackResult;
    }
}
