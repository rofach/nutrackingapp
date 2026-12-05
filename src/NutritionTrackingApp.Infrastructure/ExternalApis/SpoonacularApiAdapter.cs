using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.DTOs.Recipes;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Products;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Infrastructure.ExternalApis;

public class SpoonacularApiAdapter : IFoodExternalAdapter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly ExternalFoodApiOptions _options;

    public SpoonacularApiAdapter(HttpClient httpClient, ExternalFoodApiOptions options)
    {
        _httpClient = httpClient;
        _options = options;
    }

    public async Task<Result<IReadOnlyList<ExternalProductDto>>> SearchProductsAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.Spoonacular.ApiKey))
        {
            return Result.Failure<IReadOnlyList<ExternalProductDto>>(
                Error.ServiceUnavailable("SpoonacularNotConfigured", "Spoonacular API key is not configured."));
        }

        var url = $"food/products/search?query={Uri.EscapeDataString(query)}&number=10&addProductInformation=true&apiKey={Uri.EscapeDataString(_options.Spoonacular.ApiKey)}";

        try
        {
            using var response = await _httpClient.GetAsync(url, cancellationToken);

            if (response.StatusCode is HttpStatusCode.PaymentRequired or HttpStatusCode.TooManyRequests)
            {
                return Result.Failure<IReadOnlyList<ExternalProductDto>>(
                    Error.ServiceUnavailable("SpoonacularQuotaExceeded", "Spoonacular API quota exceeded."));
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<ExternalProductDto>>(
                    Error.ServiceUnavailable("ExternalApiUnavailable", $"Spoonacular API returned status {(int)response.StatusCode}."));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<SpoonacularProductSearchResponse>(stream, JsonOptions, cancellationToken);

            if (payload?.Products is null || payload.Products.Count == 0)
                return Result.Success<IReadOnlyList<ExternalProductDto>>(Array.Empty<ExternalProductDto>());

            var results = payload.Products
                .Where(p => !string.IsNullOrWhiteSpace(p.Title))
                .Select(MapToExternalProduct)
                .ToList();

            return Result.Success<IReadOnlyList<ExternalProductDto>>(results);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<ExternalProductDto>>(
                Error.ServiceUnavailable("ExternalApiTimeout", "Spoonacular API request timed out."));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return Result.Failure<IReadOnlyList<ExternalProductDto>>(
                Error.ServiceUnavailable("ExternalApiUnavailable", "Failed to communicate with Spoonacular API."));
        }
    }

    public async Task<Result<IReadOnlyList<RecipeDto>>> SearchRecipesByIngredientsAsync(
        IReadOnlyList<string> ingredients,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.Spoonacular.ApiKey))
        {
            return Result.Failure<IReadOnlyList<RecipeDto>>(
                Error.ServiceUnavailable("SpoonacularNotConfigured", "Spoonacular API key is not configured."));
        }

        var csv = string.Join(",", ingredients);
        var url = $"recipes/findByIngredients?ingredients={Uri.EscapeDataString(csv)}&number={limit}&ranking=1&ignorePantry=true&apiKey={Uri.EscapeDataString(_options.Spoonacular.ApiKey)}";

        try
        {
            using var response = await _httpClient.GetAsync(url, cancellationToken);

            if (response.StatusCode is HttpStatusCode.PaymentRequired or HttpStatusCode.TooManyRequests)
            {
                return Result.Failure<IReadOnlyList<RecipeDto>>(
                    Error.ServiceUnavailable("SpoonacularQuotaExceeded", "Spoonacular API quota exceeded."));
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<RecipeDto>>(
                    Error.ServiceUnavailable("ExternalApiUnavailable", $"Spoonacular API returned status {(int)response.StatusCode}."));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<List<SpoonacularRecipeItem>>(stream, JsonOptions, cancellationToken);

            if (payload is null || payload.Count == 0)
                return Result.Success<IReadOnlyList<RecipeDto>>(Array.Empty<RecipeDto>());

            var results = payload
                .Where(r => !string.IsNullOrWhiteSpace(r.Title))
                .Select(r => new RecipeDto(
                    $"spoonacular:{r.Id}",
                    r.Title!.Trim(),
                    r.Image,
                    (r.UsedIngredients ?? []).Where(i => !string.IsNullOrWhiteSpace(i.Name)).Select(i => i.Name!.Trim()).ToList(),
                    (r.MissedIngredients ?? []).Where(i => !string.IsNullOrWhiteSpace(i.Name)).Select(i => i.Name!.Trim()).ToList(),
                    ProductSource.Spoonacular))
                .ToList();

            return Result.Success<IReadOnlyList<RecipeDto>>(results);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<RecipeDto>>(
                Error.ServiceUnavailable("ExternalApiTimeout", "Spoonacular API request timed out."));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return Result.Failure<IReadOnlyList<RecipeDto>>(
                Error.ServiceUnavailable("ExternalApiUnavailable", "Failed to communicate with Spoonacular API."));
        }
    }

    private static ExternalProductDto MapToExternalProduct(SpoonacularProductItem item)
    {
        var scale = ComputePer100gScale(item.Servings);
        var nutrients = item.Nutrition?.Nutrients ?? [];

        var calories = Normalize(FindNutrient(nutrients, "Calories"), scale);
        var protein = Normalize(FindNutrient(nutrients, "Protein"), scale);
        var fat = Normalize(FindNutrient(nutrients, "Fat"), scale);
        var carbs = Normalize(FindNutrient(nutrients, "Carbohydrates"), scale);

        var vitaminA = NormalizeNullable(FindNutrient(nutrients, "Vitamin A"), scale);
        var vitaminC = NormalizeNullable(FindNutrient(nutrients, "Vitamin C"), scale);
        var vitaminD = NormalizeNullable(FindNutrient(nutrients, "Vitamin D"), scale);
        var vitaminB12 = NormalizeNullable(FindNutrient(nutrients, "Vitamin B12"), scale);
        var calcium = NormalizeNullable(FindNutrient(nutrients, "Calcium"), scale);
        var iron = NormalizeNullable(FindNutrient(nutrients, "Iron"), scale);
        var potassium = NormalizeNullable(FindNutrient(nutrients, "Potassium"), scale);
        var sodium = NormalizeNullable(FindNutrient(nutrients, "Sodium"), scale);

        ProductMicronutrientsDto? micronutrients = null;
        if (vitaminA.HasValue || vitaminC.HasValue || vitaminD.HasValue || vitaminB12.HasValue ||
            calcium.HasValue || iron.HasValue || potassium.HasValue || sodium.HasValue)
        {
            micronutrients = new ProductMicronutrientsDto(
                vitaminA, vitaminC, vitaminD, vitaminB12, calcium, iron, potassium, sodium);
        }

        var category = !string.IsNullOrWhiteSpace(item.Aisle)
            ? item.Aisle.Trim()
            : item.Breadcrumbs?.FirstOrDefault(b => !string.IsNullOrWhiteSpace(b))?.Trim();

        return new ExternalProductDto(
            $"spoonacular:{item.Id}",
            ProductSource.Spoonacular,
            item.Title!.Trim(),
            category,
            calories,
            protein,
            fat,
            carbs,
            micronutrients,
            ImageUrl: string.IsNullOrWhiteSpace(item.Image) ? null : item.Image.Trim());
    }

    private static double ComputePer100gScale(SpoonacularServings? servings)
    {
        if (servings?.Size is null || servings.Size <= 0 || string.IsNullOrWhiteSpace(servings.Unit))
            return 1.0;

        var unit = servings.Unit.Trim().ToLowerInvariant();
        if (unit is "g" or "gram" or "grams" or "ml" or "milliliter" or "milliliters")
            return 100.0 / servings.Size.Value;

        if (unit is "oz" or "ounce" or "ounces")
            return 100.0 / (servings.Size.Value * 28.3495);

        return 1.0;
    }

    private static double? FindNutrient(IReadOnlyList<SpoonacularNutrient> nutrients, string name)
    {
        var match = nutrients.FirstOrDefault(n =>
            string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase));
        return match?.Amount;
    }

    private static double Normalize(double? value, double scale) =>
        value.HasValue && value.Value >= 0 ? Math.Round(value.Value * scale, 1) : 0.0;

    private static double? NormalizeNullable(double? value, double scale) =>
        value.HasValue && value.Value >= 0 ? Math.Round(value.Value * scale, 2) : null;

    private sealed class SpoonacularProductSearchResponse
    {
        [JsonPropertyName("products")]
        public List<SpoonacularProductItem>? Products { get; set; }
    }

    private sealed class SpoonacularProductItem
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("aisle")]
        public string? Aisle { get; set; }

        [JsonPropertyName("breadcrumbs")]
        public List<string>? Breadcrumbs { get; set; }

        [JsonPropertyName("servings")]
        public SpoonacularServings? Servings { get; set; }

        [JsonPropertyName("nutrition")]
        public SpoonacularNutrition? Nutrition { get; set; }

        [JsonPropertyName("image")]
        public string? Image { get; set; }
    }

    private sealed class SpoonacularServings
    {
        [JsonPropertyName("size")]
        public double? Size { get; set; }

        [JsonPropertyName("unit")]
        public string? Unit { get; set; }
    }

    private sealed class SpoonacularNutrition
    {
        [JsonPropertyName("nutrients")]
        public List<SpoonacularNutrient>? Nutrients { get; set; }
    }

    private sealed class SpoonacularNutrient
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("amount")]
        public double? Amount { get; set; }
    }

    private sealed class SpoonacularRecipeItem
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("image")]
        public string? Image { get; set; }

        [JsonPropertyName("usedIngredients")]
        public List<SpoonacularRecipeIngredient>? UsedIngredients { get; set; }

        [JsonPropertyName("missedIngredients")]
        public List<SpoonacularRecipeIngredient>? MissedIngredients { get; set; }
    }

    private sealed class SpoonacularRecipeIngredient
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }
}
