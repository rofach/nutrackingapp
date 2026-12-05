using System.Text.Json;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.DTOs.Recipes;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Products;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Infrastructure.ExternalApis;

public class OpenFoodFactsAdapter : IFoodExternalAdapter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly OpenFoodFactsOptions _options;

    public OpenFoodFactsAdapter(HttpClient httpClient, ExternalFoodApiOptions? options = null)
    {
        _httpClient = httpClient;
        _options = options?.OpenFoodFacts ?? new OpenFoodFactsOptions();
    }

    public async Task<Result<IReadOnlyList<ExternalProductDto>>> SearchProductsAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        var url = OpenFoodFactsQueryBuilder.BuildSearchUrl(query, _options);
        if (string.IsNullOrEmpty(url))
            return Result.Success<IReadOnlyList<ExternalProductDto>>(Array.Empty<ExternalProductDto>());

        try
        {
            using var response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<ExternalProductDto>>(
                    Error.ServiceUnavailable("ExternalApiUnavailable", $"OpenFoodFacts API returned status {(int)response.StatusCode}."));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<OpenFoodFactsSearchResponse>(stream, JsonOptions, cancellationToken);

            if (payload is null || payload.Items.Count == 0)
                return Result.Success<IReadOnlyList<ExternalProductDto>>(Array.Empty<ExternalProductDto>());

            var filtered = OpenFoodFactsProductFilter.FilterAndRank(payload.Items, _options);
            var results = filtered
                .Select(item => MapToExternalProduct(item, _options.FilterRussianLanguage))
                .ToList();

            return Result.Success<IReadOnlyList<ExternalProductDto>>(results);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<ExternalProductDto>>(
                Error.ServiceUnavailable("ExternalApiTimeout", "OpenFoodFacts API request timed out."));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return Result.Failure<IReadOnlyList<ExternalProductDto>>(
                Error.ServiceUnavailable("ExternalApiUnavailable", "Failed to communicate with OpenFoodFacts API."));
        }
    }

    public Task<Result<IReadOnlyList<RecipeDto>>> SearchRecipesByIngredientsAsync(
        IReadOnlyList<string> ingredients,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Result.Success<IReadOnlyList<RecipeDto>>(Array.Empty<RecipeDto>()));
    }

    private static ExternalProductDto MapToExternalProduct(OpenFoodFactsProductItem item, bool filterRussianLanguage)
    {
        var n = item.Nutriments;
        var calories = NonNegativeRounded(n?.EnergyKcal100g, 1);
        var protein = NonNegativeRounded(n?.Proteins100g, 1);
        var fat = NonNegativeRounded(n?.Fat100g, 1);
        var carbs = NonNegativeRounded(n?.Carbohydrates100g, 1);

        var vitaminA = GramsToMcg(n?.VitaminA100g);
        var vitaminC = GramsToMg(n?.VitaminC100g);
        var vitaminD = GramsToMcg(n?.VitaminD100g);
        var vitaminB12 = GramsToMcg(n?.VitaminB12100g);
        var calcium = GramsToMg(n?.Calcium100g);
        var iron = GramsToMg(n?.Iron100g);
        var potassium = GramsToMg(n?.Potassium100g);
        var sodium = GramsToMg(n?.Sodium100g);

        ProductMicronutrientsDto? micronutrients = null;
        if (vitaminA.HasValue || vitaminC.HasValue || vitaminD.HasValue || vitaminB12.HasValue ||
            calcium.HasValue || iron.HasValue || potassium.HasValue || sodium.HasValue)
        {
            micronutrients = new ProductMicronutrientsDto(
                VitaminAMcg: vitaminA,
                VitaminCMg: vitaminC,
                VitaminDMcg: vitaminD,
                VitaminB12Mcg: vitaminB12,
                CalciumMg: calcium,
                IronMg: iron,
                PotassiumMg: potassium,
                SodiumMg: sodium);
        }

        var categoryTags = item.Categories is { Count: > 0 } ? item.Categories : item.CategoriesTags;
        var category = categoryTags?
            .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t))
            ?.Split(':').LastOrDefault()?.Replace('-', ' ');

        var name = OpenFoodFactsProductFilter.ResolveProductName(item, filterRussianLanguage)!;
        var restrictedFor = OpenFoodFactsDietaryMapper.MapRestrictions(item);
        var brand = item.GetBrandText();
        var ingredientsText = item.GetIngredientsText();
        var allergens = item.GetAllergenTags();
        var traces = item.GetTraceTags();
        var imageUrl = item.GetImageUrl();

        return new ExternalProductDto(
            $"openfoodfacts:{item.Code!.Trim()}",
            ProductSource.OpenFoodFacts,
            name,
            category,
            calories,
            protein,
            fat,
            carbs,
            micronutrients,
            restrictedFor,
            brand,
            ingredientsText,
            allergens,
            traces,
            imageUrl);
    }

    private static double NonNegativeRounded(double? value, int decimals) =>
        value.HasValue && value.Value >= 0 ? Math.Round(value.Value, decimals) : 0.0;

    private static double? GramsToMg(double? grams) =>
        grams.HasValue && grams.Value >= 0 ? Math.Round(grams.Value * 1000.0, 2) : null;

    private static double? GramsToMcg(double? grams) =>
        grams.HasValue && grams.Value >= 0 ? Math.Round(grams.Value * 1_000_000.0, 2) : null;
}
