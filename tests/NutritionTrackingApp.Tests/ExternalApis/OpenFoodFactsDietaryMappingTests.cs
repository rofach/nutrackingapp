using System.Net;
using System.Text;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.ExternalApis;

namespace NutritionTrackingApp.Tests.ExternalApis;

public class OpenFoodFactsDietaryMappingTests
{
    [Fact]
    public void QueryBuilder_IncludesAllergenAndAnalysisFields()
    {
        var url = OpenFoodFactsQueryBuilder.BuildSearchUrl("молоко", new());

        Assert.Contains("&fields=", url);
        Assert.Contains("allergens", url);
        Assert.Contains("traces", url);
        Assert.Contains("labels", url);
        Assert.Contains("ingredients_analysis", url);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_MapsAllergensTracesAndIngredientsAnalysisToRestrictedFor()
    {
        const string json = """
        {
          "hits": [
            {
              "code": "4820001112223",
              "product_name_uk": "Печиво з горіхами",
              "lang": "uk",
              "countries": ["en:ukraine"],
              "allergens": ["en:gluten", "en:eggs", "en:milk"],
              "traces": ["en:nuts", "en:soybeans"],
              "ingredients_analysis": ["en:non-vegan"],
              "nutriments": { "energy-kcal_100g": 450 }
            }
          ]
        }
        """;

        var sut = new OpenFoodFactsAdapter(CreateClient(json));
        var result = await sut.SearchProductsAsync("печиво");

        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.NotNull(product.RestrictedFor);
        Assert.Contains(DietaryRestriction.GlutenFree, product.RestrictedFor);
        Assert.Contains(DietaryRestriction.LactoseFree, product.RestrictedFor);
        Assert.Contains(DietaryRestriction.EggAllergy, product.RestrictedFor);
        Assert.Contains(DietaryRestriction.NutAllergy, product.RestrictedFor);
        Assert.Contains(DietaryRestriction.SoyAllergy, product.RestrictedFor);
        Assert.Contains(DietaryRestriction.Vegan, product.RestrictedFor);
        Assert.DoesNotContain(DietaryRestriction.Vegetarian, product.RestrictedFor);
        Assert.DoesNotContain(DietaryRestriction.SeafoodAllergy, product.RestrictedFor);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_RespectsNoGlutenAndNoLactoseLabels()
    {
        const string json = """
        {
          "hits": [
            {
              "code": "4820001113339",
              "product_name_uk": "Йогурт особливий",
              "lang": "uk",
              "countries": ["en:ukraine"],
              "allergens": ["en:milk", "en:gluten"],
              "labels": ["en:no-lactose", "en:gluten-free"],
              "ingredients_analysis": ["en:non-vegan"],
              "nutriments": { "energy-kcal_100g": 65 }
            }
          ]
        }
        """;

        var sut = new OpenFoodFactsAdapter(CreateClient(json));
        var result = await sut.SearchProductsAsync("йогурт");

        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.NotNull(product.RestrictedFor);
        Assert.DoesNotContain(DietaryRestriction.LactoseFree, product.RestrictedFor);
        Assert.DoesNotContain(DietaryRestriction.GlutenFree, product.RestrictedFor);
        Assert.Contains(DietaryRestriction.Vegan, product.RestrictedFor);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_MapsPeanutsSeafoodNonVegetarianAndStringTags()
    {
        const string json = """
        {
          "products": [
            {
              "code": "5900001114445",
              "product_name_en": "Peanut Shrimp Salad",
              "lang": "en",
              "countries": ["en:poland"],
              "allergens": "en:crustaceans, en:peanuts",
              "traces_tags": ["en:fish", "en:molluscs"],
              "labels": "en:no-gluten",
              "ingredients_analysis_tags": ["en:non-vegetarian"],
              "nutriments": { "energy-kcal_100g": 210 }
            }
          ]
        }
        """;

        var sut = new OpenFoodFactsAdapter(CreateClient(json));
        var result = await sut.SearchProductsAsync("salad");

        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.NotNull(product.RestrictedFor);
        Assert.Contains(DietaryRestriction.NutAllergy, product.RestrictedFor);
        Assert.Contains(DietaryRestriction.SeafoodAllergy, product.RestrictedFor);
        Assert.Contains(DietaryRestriction.Vegan, product.RestrictedFor);
        Assert.Contains(DietaryRestriction.Vegetarian, product.RestrictedFor);
    }

    [Fact]
    public void QueryBuilder_IncludesMetadataFieldsForDetailsView()
    {
        var url = OpenFoodFactsQueryBuilder.BuildSearchUrl("шоколад", new());

        Assert.Contains("ingredients_text", url);
        Assert.Contains("ingredients_text_uk", url);
        Assert.Contains("ingredients_text_en", url);
        Assert.Contains("image_front_url", url);
        Assert.Contains("image_front_small_url", url);
        Assert.Contains("image_url", url);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_MapsBrandIngredientsAllergensTracesAndImageUrl()
    {
        const string json = """
        {
          "hits": [
            {
              "code": "4820009998881",
              "product_name_uk": "Шоколад молочний",
              "lang": "uk",
              "countries": ["en:ukraine"],
              "brands": ["Світоч", "Nestle", "світоч"],
              "ingredients_text": "Default ingredients",
              "ingredients_text_en": "Sugar, cocoa butter, milk powder",
              "ingredients_text_uk": "Цукор, какао-масло, молоко сухе незбиране.",
              "allergens": ["en:milk", "en:soybeans"],
              "traces": ["en:nuts", "en:gluten"],
              "image_front_url": "https://images.openfoodfacts.org/images/products/482/000/999/8881/front_uk.jpg",
              "image_front_small_url": "https://images.openfoodfacts.org/images/products/482/000/999/8881/front_uk.200.jpg",
              "nutriments": { "energy-kcal_100g": 540, "proteins_100g": 7.0, "fat_100g": 31.0, "carbohydrates_100g": 57.0 }
            }
          ]
        }
        """;

        var sut = new OpenFoodFactsAdapter(CreateClient(json));
        var result = await sut.SearchProductsAsync("шоколад");

        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.Equal("Світоч, Nestle", product.Brand);
        Assert.Equal("Цукор, какао-масло, молоко сухе незбиране.", product.IngredientsText);
        Assert.Equal("https://images.openfoodfacts.org/images/products/482/000/999/8881/front_uk.jpg", product.ImageUrl);
        Assert.NotNull(product.Allergens);
        Assert.Contains("en:milk", product.Allergens);
        Assert.Contains("en:soybeans", product.Allergens);
        Assert.NotNull(product.Traces);
        Assert.Contains("en:nuts", product.Traces);
        Assert.Contains("en:gluten", product.Traces);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_FallsBackForIngredientsAndImageUrl_AndIgnoresInvalidImageScheme()
    {
        const string json = """
        {
          "hits": [
            {
              "code": "4820007776665",
              "product_name_uk": "Вівсяні пластівці",
              "lang": "uk",
              "countries": ["en:ukraine"],
              "brands": "Геркулес",
              "ingredients_text_en": "Whole grain oat flakes",
              "image_front_url": "javascript:alert(1)",
              "image_front_small_url": "https://images.openfoodfacts.org/oats.200.jpg",
              "nutriments": { "energy-kcal_100g": 360 }
            }
          ]
        }
        """;

        var sut = new OpenFoodFactsAdapter(CreateClient(json));
        var result = await sut.SearchProductsAsync("вівсянка");

        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.Equal("Геркулес", product.Brand);
        Assert.Equal("Whole grain oat flakes", product.IngredientsText);
        Assert.Equal("https://images.openfoodfacts.org/oats.200.jpg", product.ImageUrl);
    }

    private static HttpClient CreateClient(string json)
    {
        return new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        }))
        {
            BaseAddress = new Uri("https://search.openfoodfacts.org/")
        };
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }
}
