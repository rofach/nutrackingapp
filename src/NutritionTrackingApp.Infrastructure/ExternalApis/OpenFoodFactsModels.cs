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

    [JsonPropertyName("allergens")]
    public JsonElement? Allergens { get; set; }

    [JsonPropertyName("allergens_tags")]
    public List<string>? AllergensTags { get; set; }

    [JsonPropertyName("traces")]
    public JsonElement? Traces { get; set; }

    [JsonPropertyName("traces_tags")]
    public List<string>? TracesTags { get; set; }

    [JsonPropertyName("labels")]
    public JsonElement? Labels { get; set; }

    [JsonPropertyName("labels_tags")]
    public List<string>? LabelsTags { get; set; }

    [JsonPropertyName("ingredients_analysis")]
    public JsonElement? IngredientsAnalysis { get; set; }

    [JsonPropertyName("ingredients_analysis_tags")]
    public List<string>? IngredientsAnalysisTags { get; set; }

    [JsonPropertyName("ingredients_text")]
    public string? IngredientsText { get; set; }

    [JsonPropertyName("ingredients_text_uk")]
    public string? IngredientsTextUk { get; set; }

    [JsonPropertyName("ingredients_text_en")]
    public string? IngredientsTextEn { get; set; }

    [JsonPropertyName("image_front_url")]
    public string? ImageFrontUrl { get; set; }

    [JsonPropertyName("image_front_small_url")]
    public string? ImageFrontSmallUrl { get; set; }

    [JsonPropertyName("image_url")]
    public string? ImageUrl { get; set; }

    [JsonPropertyName("nutriments")]
    public OpenFoodFactsNutriments? Nutriments { get; set; }

    public IReadOnlyList<string> GetAllergenTags() => ExtractTags(Allergens, AllergensTags);

    public IReadOnlyList<string> GetTraceTags() => ExtractTags(Traces, TracesTags);

    public IReadOnlyList<string> GetLabelTags() => ExtractTags(Labels, LabelsTags);

    public IReadOnlyList<string> GetIngredientsAnalysisTags() =>
        ExtractTags(IngredientsAnalysis, IngredientsAnalysisTags);

    public string? GetBrandText()
    {
        var brands = GetBrandValues()
            .Select(b => b.Trim())
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return brands.Count > 0 ? string.Join(", ", brands) : null;
    }

    public string? GetIngredientsText()
    {
        if (!string.IsNullOrWhiteSpace(IngredientsTextUk))
            return IngredientsTextUk.Trim();

        if (!string.IsNullOrWhiteSpace(IngredientsTextEn))
            return IngredientsTextEn.Trim();

        if (!string.IsNullOrWhiteSpace(IngredientsText))
            return IngredientsText.Trim();

        return null;
    }

    public string? GetImageUrl()
    {
        string?[] candidates = [ImageFrontUrl, ImageUrl, ImageFrontSmallUrl];
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                continue;

            var trimmed = candidate.Trim();
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                return trimmed;
            }
        }

        return null;
    }

    private static IReadOnlyList<string> ExtractTags(JsonElement? element, List<string>? fallbackTags)
    {
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (element.HasValue)
        {
            var value = element.Value;
            if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in value.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        AddSplitTokens(item.GetString(), tags);
                    }
                }
            }
            else if (value.ValueKind == JsonValueKind.String)
            {
                AddSplitTokens(value.GetString(), tags);
            }
        }

        if (fallbackTags is not null)
        {
            foreach (var tag in fallbackTags)
            {
                AddSplitTokens(tag, tags);
            }
        }

        return tags.ToList();
    }

    private static void AddSplitTokens(string? raw, HashSet<string> target)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return;

        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!string.IsNullOrWhiteSpace(part))
                target.Add(part.ToLowerInvariant());
        }
    }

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
