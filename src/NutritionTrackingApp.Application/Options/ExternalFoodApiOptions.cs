using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Options;

public class ExternalFoodApiOptions
{
    public const string SectionName = "ExternalFoodApis";

    public ExternalFoodProviderMode ProviderMode { get; set; } = ExternalFoodProviderMode.OpenFoodFactsOnly;
    public bool EnableLocalCaching { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 3;
    public SpoonacularOptions Spoonacular { get; set; } = new();
    public OpenFoodFactsOptions OpenFoodFacts { get; set; } = new();
}

public class SpoonacularOptions
{
    public string BaseUrl { get; set; } = "https://api.spoonacular.com";
    public string ApiKey { get; set; } = string.Empty;
}

public class OpenFoodFactsOptions
{
    public string BaseUrl { get; set; } = "https://world.openfoodfacts.org";
    public string UserAgent { get; set; } = "NutritionTrackingApp/1.0";
}
