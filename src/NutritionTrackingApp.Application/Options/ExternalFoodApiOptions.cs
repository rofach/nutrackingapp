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
    public string SearchBaseUrl { get; set; } = "https://search.openfoodfacts.org";
    public string UserAgent { get; set; } = "NutritionTrackingApp/1.0";
    public int FetchPageSize { get; set; } = 30;
    public int MaxResults { get; set; } = 10;
    public bool FilterRussianLanguage { get; set; } = true;
    public List<string> SearchLanguages { get; set; } = ["uk", "en"];
    public List<string> ExcludedCountries { get; set; } = ["en:russia", "en:belarus"];
    public List<string> ExcludedBarcodePrefixes { get; set; } = ["46", "481"];
    public List<string> PriorityCountries { get; set; } = ["en:ukraine"];
    public List<string> EuropeanCountries { get; set; } =
    [
        "en:poland",
        "en:germany",
        "en:france",
        "en:italy",
        "en:spain",
        "en:netherlands",
        "en:belgium",
        "en:austria",
        "en:czech-republic",
        "en:slovakia",
        "en:hungary",
        "en:romania",
        "en:lithuania",
        "en:latvia",
        "en:estonia",
        "en:switzerland",
        "en:united-kingdom",
        "en:sweden",
        "en:denmark",
        "en:finland",
        "en:portugal",
        "en:greece",
        "en:bulgaria",
        "en:croatia",
        "en:slovenia",
        "en:ireland",
        "en:norway",
        "en:luxembourg",
        "en:moldova",
        "en:cyprus",
        "en:malta",
        "en:iceland"
    ];
}
