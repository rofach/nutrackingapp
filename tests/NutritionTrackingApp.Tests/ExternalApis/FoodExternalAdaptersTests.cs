using System.Net;
using System.Text;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.ExternalApis;

namespace NutritionTrackingApp.Tests.ExternalApis;

public class FoodExternalAdaptersTests
{
    [Fact]
    public async Task SpoonacularAdapter_NormalizesNutrientsTo100gAndMapsOptionalVitamins()
    {
        const string json = """
        {
          "products": [
            {
              "id": 42,
              "title": "Protein Bar",
              "aisle": "Health Foods",
              "servings": { "size": 50.0, "unit": "g" },
              "nutrition": {
                "nutrients": [
                  { "name": "Calories", "amount": 200.0 },
                  { "name": "Protein", "amount": 20.0 },
                  { "name": "Fat", "amount": 6.0 },
                  { "name": "Carbohydrates", "amount": 18.0 },
                  { "name": "Vitamin C", "amount": 12.5 },
                  { "name": "Iron", "amount": 2.0 }
                ]
              }
            }
          ]
        }
        """;

        var httpClient = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var options = new ExternalFoodApiOptions
        {
            Spoonacular = new SpoonacularOptions { ApiKey = "test-key" }
        };
        var sut = new SpoonacularApiAdapter(httpClient, options);

        var result = await sut.SearchProductsAsync("protein bar");

        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.Equal("spoonacular:42", product.ExternalId);
        Assert.Equal(ProductSource.Spoonacular, product.Source);
        Assert.Equal(400.0, product.Calories);
        Assert.Equal(40.0, product.ProteinGrams);
        Assert.Equal(12.0, product.FatGrams);
        Assert.Equal(36.0, product.CarbsGrams);
        Assert.NotNull(product.Micronutrients);
        Assert.Equal(25.0, product.Micronutrients.VitaminCMg);
        Assert.Equal(4.0, product.Micronutrients.IronMg);
        Assert.Null(product.Micronutrients.VitaminAMcg);
    }

    [Fact]
    public async Task SpoonacularAdapter_WhenQuotaExceeded402_ReturnsServiceUnavailableFailure()
    {
        var httpClient = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.PaymentRequired));
        var options = new ExternalFoodApiOptions
        {
            Spoonacular = new SpoonacularOptions { ApiKey = "test-key" }
        };
        var sut = new SpoonacularApiAdapter(httpClient, options);

        var result = await sut.SearchProductsAsync("apple");

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.ServiceUnavailable, result.Error.Type);
        Assert.Equal("SpoonacularQuotaExceeded", result.Error.Code);
    }

    [Fact]
    public async Task SpoonacularAdapter_WhenTimeoutOccurs_ReturnsExternalApiTimeout()
    {
        var httpClient = CreateClient(_ => throw new TaskCanceledException("Simulated timeout"));
        var options = new ExternalFoodApiOptions
        {
            Spoonacular = new SpoonacularOptions { ApiKey = "test-key" }
        };
        var sut = new SpoonacularApiAdapter(httpClient, options);

        var result = await sut.SearchProductsAsync("apple");

        Assert.True(result.IsFailure);
        Assert.Equal("ExternalApiTimeout", result.Error.Code);
    }

    [Fact]
    public async Task SpoonacularAdapter_SearchRecipesByIngredients_MapsRecipes()
    {
        const string json = """
        [
          {
            "id": 716429,
            "title": "Chicken Rice Bowl",
            "image": "https://img.spoonacular.com/recipes/716429.jpg",
            "usedIngredients": [{ "name": "chicken" }, { "name": "rice" }],
            "missedIngredients": [{ "name": "soy sauce" }]
          }
        ]
        """;

        var httpClient = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var options = new ExternalFoodApiOptions
        {
            Spoonacular = new SpoonacularOptions { ApiKey = "test-key" }
        };
        var sut = new SpoonacularApiAdapter(httpClient, options);

        var result = await sut.SearchRecipesByIngredientsAsync(["chicken", "rice"], 5);

        Assert.True(result.IsSuccess);
        var recipe = Assert.Single(result.Value);
        Assert.Equal("spoonacular:716429", recipe.ExternalId);
        Assert.Equal("Chicken Rice Bowl", recipe.Title);
        Assert.Equal(["chicken", "rice"], recipe.UsedIngredients);
        Assert.Equal(["soy sauce"], recipe.MissedIngredients);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_ParsesPer100gValuesWithNullVitaminsWhenAbsent()
    {
        const string json = """
        {
          "products": [
            {
              "code": "482000123",
              "product_name": "Buckwheat Groats",
              "categories_tags": ["en:cereals-and-potatoes"],
              "nutriments": {
                "energy-kcal_100g": 343.0,
                "proteins_100g": 13.3,
                "fat_100g": 3.4,
                "carbohydrates_100g": 71.5
              }
            }
          ]
        }
        """;

        var httpClient = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var sut = new OpenFoodFactsAdapter(httpClient);

        var result = await sut.SearchProductsAsync("buckwheat");

        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.Equal("openfoodfacts:482000123", product.ExternalId);
        Assert.Equal(ProductSource.OpenFoodFacts, product.Source);
        Assert.Equal(343.0, product.Calories);
        Assert.Equal(13.3, product.ProteinGrams);
        Assert.Null(product.Micronutrients);
    }

    [Fact]
    public async Task CompositeAdapter_InFallbackMode_FallsBackToOpenFoodFactsWhenSpoonacularQuotaExceeded()
    {
        var spoonacularCalled = false;
        var openFoodFactsCalled = false;

        var spoonacularClient = CreateClient(_ =>
        {
            spoonacularCalled = true;
            return new HttpResponseMessage(HttpStatusCode.PaymentRequired);
        });

        const string offJson = """
        {
          "products": [
            {
              "code": "999",
              "product_name": "Fallback Apple",
              "nutriments": { "energy-kcal_100g": 52, "proteins_100g": 0.3, "fat_100g": 0.2, "carbohydrates_100g": 14 }
            }
          ]
        }
        """;

        var offClient = CreateClient(_ =>
        {
            openFoodFactsCalled = true;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(offJson, Encoding.UTF8, "application/json")
            };
        });

        var options = new ExternalFoodApiOptions
        {
            ProviderMode = ExternalFoodProviderMode.SpoonacularWithFallback,
            Spoonacular = new SpoonacularOptions { ApiKey = "test-key" }
        };

        var sut = new CompositeFoodExternalAdapter(
            new SpoonacularApiAdapter(spoonacularClient, options),
            new OpenFoodFactsAdapter(offClient),
            options);

        var result = await sut.SearchProductsAsync("apple");

        Assert.True(spoonacularCalled);
        Assert.True(openFoodFactsCalled);
        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.Equal(ProductSource.OpenFoodFacts, product.Source);
        Assert.Equal("Fallback Apple", product.Name);
    }

    [Fact]
    public async Task CompositeAdapter_InSpoonacularOnlyMode_DoesNotCallOpenFoodFactsOnFailure()
    {
        var openFoodFactsCalled = false;

        var spoonacularClient = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var offClient = CreateClient(_ =>
        {
            openFoodFactsCalled = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var options = new ExternalFoodApiOptions
        {
            ProviderMode = ExternalFoodProviderMode.SpoonacularOnly,
            Spoonacular = new SpoonacularOptions { ApiKey = "test-key" }
        };

        var sut = new CompositeFoodExternalAdapter(
            new SpoonacularApiAdapter(spoonacularClient, options),
            new OpenFoodFactsAdapter(offClient),
            options);

        var result = await sut.SearchProductsAsync("apple");

        Assert.False(openFoodFactsCalled);
        Assert.True(result.IsFailure);
        Assert.Equal("SpoonacularQuotaExceeded", result.Error.Code);
    }

    [Fact]
    public async Task CompositeAdapter_InOpenFoodFactsOnlyMode_SkipsSpoonacularAndReturnsEmptyForRecipes()
    {
        var spoonacularCalled = false;

        var spoonacularClient = CreateClient(_ =>
        {
            spoonacularCalled = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        const string offJson = """{ "products": [] }""";
        var offClient = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(offJson, Encoding.UTF8, "application/json")
        });

        var options = new ExternalFoodApiOptions
        {
            ProviderMode = ExternalFoodProviderMode.OpenFoodFactsOnly,
            Spoonacular = new SpoonacularOptions { ApiKey = "test-key" }
        };

        var sut = new CompositeFoodExternalAdapter(
            new SpoonacularApiAdapter(spoonacularClient, options),
            new OpenFoodFactsAdapter(offClient),
            options);

        var productsResult = await sut.SearchProductsAsync("apple");
        var recipesResult = await sut.SearchRecipesByIngredientsAsync(["apple"]);

        Assert.False(spoonacularCalled);
        Assert.True(productsResult.IsSuccess);
        Assert.Empty(productsResult.Value);
        Assert.True(recipesResult.IsSuccess);
        Assert.Empty(recipesResult.Value);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_PrefersUkrainianNameAndMapsVitaminsADAndB12()
    {
        const string json = """
        {
          "products": [
            {
              "code": "482000555",
              "product_name": "Fortified Milk",
              "product_name_uk": "Молоко збагачене",
              "nutriments": {
                "energy-kcal_100g": 52.0,
                "proteins_100g": 3.2,
                "fat_100g": 2.5,
                "carbohydrates_100g": 4.7,
                "vitamin-a_100g": 0.000046,
                "vitamin-d_100g": 0.0000015,
                "vitamin-b12_100g": 0.00000045
              }
            }
          ]
        }
        """;

        var httpClient = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var sut = new OpenFoodFactsAdapter(httpClient);

        var result = await sut.SearchProductsAsync("молоко");

        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.Equal("Молоко збагачене", product.Name);
        Assert.NotNull(product.Micronutrients);
        Assert.Equal(46.0, product.Micronutrients.VitaminAMcg);
        Assert.Equal(1.5, product.Micronutrients.VitaminDMcg);
        Assert.Equal(0.45, product.Micronutrients.VitaminB12Mcg);
    }

    [Fact]
    public async Task CompositeAdapter_InOpenFoodFactsWithFallbackMode_FallsBackToSpoonacularWhenOpenFoodFactsFails()
    {
        var offCalled = false;
        var spoonacularCalled = false;

        var offClient = CreateClient(_ =>
        {
            offCalled = true;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });

        const string spoonacularJson = """
        {
          "products": [
            {
              "id": 77,
              "title": "Spoonacular Backup Yogurt",
              "servings": { "size": 100.0, "unit": "g" },
              "nutrition": {
                "nutrients": [
                  { "name": "Calories", "amount": 60.0 },
                  { "name": "Protein", "amount": 10.0 },
                  { "name": "Fat", "amount": 0.5 },
                  { "name": "Carbohydrates", "amount": 4.0 }
                ]
              }
            }
          ]
        }
        """;

        var spoonacularClient = CreateClient(_ =>
        {
            spoonacularCalled = true;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(spoonacularJson, Encoding.UTF8, "application/json")
            };
        });

        var options = new ExternalFoodApiOptions
        {
            ProviderMode = ExternalFoodProviderMode.OpenFoodFactsWithFallback,
            Spoonacular = new SpoonacularOptions { ApiKey = "test-key" }
        };

        var sut = new CompositeFoodExternalAdapter(
            new SpoonacularApiAdapter(spoonacularClient, options),
            new OpenFoodFactsAdapter(offClient),
            options);

        var result = await sut.SearchProductsAsync("yogurt");

        Assert.True(offCalled);
        Assert.True(spoonacularCalled);
        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.Equal(ProductSource.Spoonacular, product.Source);
        Assert.Equal("Spoonacular Backup Yogurt", product.Name);
    }

    [Fact]
    public async Task SpoonacularAdapter_SearchProducts_CoversMissingKeyErrorStatusEmptyNetworkAndServingUnits()
    {
        var noKeyOptions = new ExternalFoodApiOptions { Spoonacular = new SpoonacularOptions { ApiKey = "" } };
        var noKeySut = new SpoonacularApiAdapter(CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)), noKeyOptions);
        var noKeyRes = await noKeySut.SearchProductsAsync("apple");
        Assert.Equal("SpoonacularNotConfigured", noKeyRes.Error.Code);

        var keyOptions = new ExternalFoodApiOptions { Spoonacular = new SpoonacularOptions { ApiKey = "test-key" } };

        var serverErrorSut = new SpoonacularApiAdapter(CreateClient(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)), keyOptions);
        var serverErrorRes = await serverErrorSut.SearchProductsAsync("apple");
        Assert.Equal("ExternalApiUnavailable", serverErrorRes.Error.Code);

        var emptySut = new SpoonacularApiAdapter(CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"products":[]}""", Encoding.UTF8, "application/json")
        }), keyOptions);
        var emptyRes = await emptySut.SearchProductsAsync("apple");
        Assert.True(emptyRes.IsSuccess);
        Assert.Empty(emptyRes.Value);

        var networkErrorSut = new SpoonacularApiAdapter(CreateClient(_ => throw new HttpRequestException("down")), keyOptions);
        var networkErrorRes = await networkErrorSut.SearchProductsAsync("apple");
        Assert.Equal("ExternalApiUnavailable", networkErrorRes.Error.Code);

        const string unitsJson = """
        {
          "products": [
            {
              "id": 1,
              "title": "Oz Snack",
              "breadcrumbs": ["Snacks"],
              "servings": { "size": 1.0, "unit": "oz" },
              "nutrition": { "nutrients": [{ "name": "Calories", "amount": 100.0 }] }
            },
            {
              "id": 2,
              "title": "Unknown Unit Snack",
              "servings": { "size": 1.0, "unit": "cup" },
              "nutrition": { "nutrients": [{ "name": "Calories", "amount": 150.0 }] }
            },
            {
              "id": 3,
              "title": "No Servings Snack",
              "nutrition": { "nutrients": [{ "name": "Calories", "amount": 200.0 }] }
            }
          ]
        }
        """;
        var unitsSut = new SpoonacularApiAdapter(CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(unitsJson, Encoding.UTF8, "application/json")
        }), keyOptions);
        var unitsRes = await unitsSut.SearchProductsAsync("snack");
        Assert.True(unitsRes.IsSuccess);
        Assert.Equal(3, unitsRes.Value.Count);
        Assert.Equal("Snacks", unitsRes.Value[0].Category);
        Assert.Equal(150.0, unitsRes.Value[1].Calories);
        Assert.Equal(200.0, unitsRes.Value[2].Calories);
    }

    [Fact]
    public async Task SpoonacularAdapter_SearchRecipesByIngredients_CoversErrorPathsAndEmpty()
    {
        var noKeyOptions = new ExternalFoodApiOptions { Spoonacular = new SpoonacularOptions { ApiKey = "" } };
        var noKeySut = new SpoonacularApiAdapter(CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)), noKeyOptions);
        Assert.Equal("SpoonacularNotConfigured", (await noKeySut.SearchRecipesByIngredientsAsync(["egg"])).Error.Code);

        var keyOptions = new ExternalFoodApiOptions { Spoonacular = new SpoonacularOptions { ApiKey = "test-key" } };

        var quotaSut = new SpoonacularApiAdapter(CreateClient(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)), keyOptions);
        Assert.Equal("SpoonacularQuotaExceeded", (await quotaSut.SearchRecipesByIngredientsAsync(["egg"])).Error.Code);

        var errorSut = new SpoonacularApiAdapter(CreateClient(_ => new HttpResponseMessage(HttpStatusCode.BadGateway)), keyOptions);
        Assert.Equal("ExternalApiUnavailable", (await errorSut.SearchRecipesByIngredientsAsync(["egg"])).Error.Code);

        var emptySut = new SpoonacularApiAdapter(CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("[]", Encoding.UTF8, "application/json")
        }), keyOptions);
        var emptyRes = await emptySut.SearchRecipesByIngredientsAsync(["egg"]);
        Assert.True(emptyRes.IsSuccess);
        Assert.Empty(emptyRes.Value);

        var timeoutSut = new SpoonacularApiAdapter(CreateClient(_ => throw new TaskCanceledException("timeout")), keyOptions);
        Assert.Equal("ExternalApiTimeout", (await timeoutSut.SearchRecipesByIngredientsAsync(["egg"])).Error.Code);

        var networkSut = new SpoonacularApiAdapter(CreateClient(_ => throw new HttpRequestException("offline")), keyOptions);
        Assert.Equal("ExternalApiUnavailable", (await networkSut.SearchRecipesByIngredientsAsync(["egg"])).Error.Code);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_CoversTimeoutAndNetworkFailure()
    {
        var timeoutSut = new OpenFoodFactsAdapter(CreateClient(_ => throw new TaskCanceledException("timeout")));
        Assert.Equal("ExternalApiTimeout", (await timeoutSut.SearchProductsAsync("apple")).Error.Code);

        var networkSut = new OpenFoodFactsAdapter(CreateClient(_ => throw new HttpRequestException("down")));
        Assert.Equal("ExternalApiUnavailable", (await networkSut.SearchProductsAsync("apple")).Error.Code);
    }

    [Fact]
    public async Task CompositeAdapter_SearchRecipesByIngredients_DelegatesToSpoonacularWhenAllowed()
    {
        var spoonacularClient = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("[]", Encoding.UTF8, "application/json")
        });
        var offClient = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var options = new ExternalFoodApiOptions
        {
            ProviderMode = ExternalFoodProviderMode.SpoonacularWithFallback,
            Spoonacular = new SpoonacularOptions { ApiKey = "test-key" }
        };

        var sut = new CompositeFoodExternalAdapter(
            new SpoonacularApiAdapter(spoonacularClient, options),
            new OpenFoodFactsAdapter(offClient),
            options);

        var result = await sut.SearchRecipesByIngredientsAsync(["rice"]);
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        return new HttpClient(new StubHttpMessageHandler(handler))
        {
            BaseAddress = new Uri("https://example.test/")
        };
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_handler(request));
        }
    }
}
