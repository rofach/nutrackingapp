using System.Text.Json;
using System.Text.Json.Serialization;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.DTOs.Recipes;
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

    public OpenFoodFactsAdapter(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<Result<IReadOnlyList<ExternalProductDto>>> SearchProductsAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        var url = $"cgi/search.pl?search_terms={Uri.EscapeDataString(query)}&search_simple=1&action=process&json=1&page_size=10&fields=code,product_name,product_name_uk,categories_tags,nutriments";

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

            if (payload?.Products is null || payload.Products.Count == 0)
                return Result.Success<IReadOnlyList<ExternalProductDto>>(Array.Empty<ExternalProductDto>());

            var results = payload.Products
                .Where(p => !string.IsNullOrWhiteSpace(ResolveProductName(p)) && !string.IsNullOrWhiteSpace(p.Code))
                .Select(MapToExternalProduct)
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

    private static ExternalProductDto MapToExternalProduct(OpenFoodFactsProductItem item)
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

        var category = item.CategoriesTags?
            .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t))
            ?.Split(':').LastOrDefault()?.Replace('-', ' ');

        var name = ResolveProductName(item)!;

        return new ExternalProductDto(
            $"openfoodfacts:{item.Code!.Trim()}",
            ProductSource.OpenFoodFacts,
            name,
            category,
            calories,
            protein,
            fat,
            carbs,
            micronutrients);
    }

    private static string? ResolveProductName(OpenFoodFactsProductItem item) =>
        !string.IsNullOrWhiteSpace(item.ProductNameUk)
            ? item.ProductNameUk.Trim()
            : item.ProductName?.Trim();

    private static double NonNegativeRounded(double? value, int decimals) =>
        value.HasValue && value.Value >= 0 ? Math.Round(value.Value, decimals) : 0.0;

    private static double? GramsToMg(double? grams) =>
        grams.HasValue && grams.Value >= 0 ? Math.Round(grams.Value * 1000.0, 2) : null;

    private static double? GramsToMcg(double? grams) =>
        grams.HasValue && grams.Value >= 0 ? Math.Round(grams.Value * 1_000_000.0, 2) : null;

    private sealed class OpenFoodFactsSearchResponse
    {
        [JsonPropertyName("products")]
        public List<OpenFoodFactsProductItem>? Products { get; set; }
    }

    private sealed class OpenFoodFactsProductItem
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("product_name")]
        public string? ProductName { get; set; }

        [JsonPropertyName("product_name_uk")]
        public string? ProductNameUk { get; set; }

        [JsonPropertyName("categories_tags")]
        public List<string>? CategoriesTags { get; set; }

        [JsonPropertyName("nutriments")]
        public OpenFoodFactsNutriments? Nutriments { get; set; }
    }

    private sealed class OpenFoodFactsNutriments
    {
        [JsonPropertyName("energy-kcal_100g")]
        public double? EnergyKcal100g { get; set; }

        [JsonPropertyName("proteins_100g")]
        public double? Proteins100g { get; set; }

        [JsonPropertyName("fat_100g")]
        public double? Fat100g { get; set; }

        [JsonPropertyName("carbohydrates_100g")]
        public double? Carbohydrates100g { get; set; }

        [JsonPropertyName("vitamin-a_100g")]
        public double? VitaminA100g { get; set; }

        [JsonPropertyName("vitamin-c_100g")]
        public double? VitaminC100g { get; set; }

        [JsonPropertyName("vitamin-d_100g")]
        public double? VitaminD100g { get; set; }

        [JsonPropertyName("vitamin-b12_100g")]
        public double? VitaminB12100g { get; set; }

        [JsonPropertyName("calcium_100g")]
        public double? Calcium100g { get; set; }

        [JsonPropertyName("iron_100g")]
        public double? Iron100g { get; set; }

        [JsonPropertyName("potassium_100g")]
        public double? Potassium100g { get; set; }

        [JsonPropertyName("sodium_100g")]
        public double? Sodium100g { get; set; }
    }
}
