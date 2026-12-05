using System.Text.Json;
using System.Text.Json.Serialization;

namespace NutritionTrackingApp.Infrastructure.ExternalApis;

internal sealed class OpenFoodFactsSearchResponse
{
    [JsonPropertyName("hits")]
    public List<OpenFoodFactsProductItem>? Hits { get; set; }

    [JsonPropertyName("products")]
    public List<OpenFoodFactsProductItem>? Products { get; set; }

    public IReadOnlyList<OpenFoodFactsProductItem> Items =>
        Hits is { Count: > 0 }
            ? Hits
            : Products ?? [];
}

internal sealed class OpenFoodFactsProductItem
{
    [JsonPropertyName("code")]
    public string? Code { get; set; }

    [JsonPropertyName("product_name")]
    public string? ProductName { get; set; }

    [JsonPropertyName("product_name_uk")]
    public string? ProductNameUk { get; set; }

    [JsonPropertyName("product_name_en")]
    public string? ProductNameEn { get; set; }

    [JsonPropertyName("lang")]
    public string? Lang { get; set; }

    [JsonPropertyName("lc")]
    public string? Lc { get; set; }

    [JsonPropertyName("languages")]
    public List<string>? Languages { get; set; }

    [JsonPropertyName("countries")]
    public List<string>? Countries { get; set; }

    [JsonPropertyName("origins")]
    public List<string>? Origins { get; set; }

    [JsonPropertyName("brands")]
    public JsonElement? Brands { get; set; }

    [JsonPropertyName("categories")]
    public List<string>? Categories { get; set; }

    [JsonPropertyName("categories_tags")]
    public List<string>? CategoriesTags { get; set; }

    [JsonPropertyName("nutriments")]
    public OpenFoodFactsNutriments? Nutriments { get; set; }

    public IReadOnlyList<string> GetBrandValues()
    {
        if (!Brands.HasValue)
            return Array.Empty<string>();

        var element = Brands.Value;
        if (element.ValueKind == JsonValueKind.String)
        {
            var value = element.GetString();
            return string.IsNullOrWhiteSpace(value) ? Array.Empty<string>() : [value];
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            var list = new List<string>();
            foreach (var item in element.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var value = item.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                        list.Add(value);
                }
            }
            return list;
        }

        return Array.Empty<string>();
    }
}

internal sealed class OpenFoodFactsNutriments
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
