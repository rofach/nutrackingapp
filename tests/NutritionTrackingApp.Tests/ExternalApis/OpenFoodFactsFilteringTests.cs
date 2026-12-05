using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.ExternalApis;

namespace NutritionTrackingApp.Tests.ExternalApis;

public class OpenFoodFactsFilteringTests
{
    [Fact]
    public void QueryBuilder_SanitizesLuceneSpecialCharsAndBooleanOperators()
    {
        var sanitized = OpenFoodFactsQueryBuilder.SanitizeSearchTerms("молоко + (AND OR NOT) -code:46* \"test\"?");

        Assert.Equal("молоко and or not code 46 test", sanitized);
        Assert.Equal(string.Empty, OpenFoodFactsQueryBuilder.SanitizeSearchTerms("+-()[]{}\":*?"));
    }

    [Fact]
    public void QueryBuilder_BuildsSearchALiciousUrlWithExclusionsAndUaEuBoosts()
    {
        var options = new OpenFoodFactsOptions();
        var url = OpenFoodFactsQueryBuilder.BuildSearchUrl("молоко", options);

        Assert.StartsWith("search?q=", url);
        Assert.Contains("&langs=uk&langs=en", url);
        Assert.Contains("&page_size=30", url);

        var decodedQuery = Uri.UnescapeDataString(url.Split("?q=")[1].Split("&langs=")[0]);
        Assert.Contains("countries:\"en:ukraine\"^10", decodedQuery);
        Assert.Contains("\"en:poland\"", decodedQuery);
        Assert.Contains("^4", decodedQuery);
        Assert.Contains("-code:46*", decodedQuery);
        Assert.Contains("-code:481*", decodedQuery);
        Assert.Contains("-countries:\"en:russia\"", decodedQuery);
        Assert.Contains("-countries:\"en:belarus\"", decodedQuery);
        Assert.Contains("-origins:\"en:russia\"", decodedQuery);
        Assert.Contains("-origins:\"en:belarus\"", decodedQuery);
        Assert.Contains("-lang:ru", decodedQuery);
        Assert.Contains("-(languages:\"en:russian\" AND -languages:\"en:ukrainian\")", decodedQuery);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_WhenQueryHasOnlyLuceneSymbols_ReturnsEmptyWithoutHttpCall()
    {
        var called = false;
        var client = CreateClient(_ =>
        {
            called = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var sut = new OpenFoodFactsAdapter(client);
        var result = await sut.SearchProductsAsync("---***???");

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
        Assert.False(called);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_ExcludesAggressorCountriesBarcodesAndRussianLanguageWhilePreservingMultilingualUkrainianProducts()
    {
        const string json = """
        {
          "hits": [
            {
              "code": "4602248009492",
              "product_name": "Гречка",
              "lang": "en",
              "countries": ["en:japan"],
              "nutriments": { "energy-kcal_100g": 340 }
            },
            {
              "code": "4813494063866",
              "product_name": "Гречка",
              "lang": "en",
              "countries": ["en:japan"],
              "nutriments": { "energy-kcal_100g": 335 }
            },
            {
              "code": "0099990001892",
              "product_name": "Молоко",
              "lang": "ru",
              "countries": ["en:russia"],
              "nutriments": { "energy-kcal_100g": 60 }
            },
            {
              "code": "4870055002689",
              "product_name": "Молоко с витамином D",
              "lang": "ru",
              "countries": ["en:kazakhstan"],
              "languages": ["en:russian"],
              "nutriments": { "energy-kcal_100g": 52 }
            },
            {
              "code": "4870007490380",
              "product_name": "Молоко",
              "lang": "en",
              "countries": ["en:kazakhstan"],
              "languages": ["en:english"],
              "nutriments": { "energy-kcal_100g": 51 }
            },
            {
              "code": "7000000000001",
              "product_name": "Сыр плавленый",
              "lang": "en",
              "countries": ["en:poland"],
              "nutriments": { "energy-kcal_100g": 280 }
            },
            {
              "code": "4820006531713",
              "product_name": "Молоко",
              "product_name_uk": "Молоко Славія",
              "lang": "uk",
              "countries": ["en:ukraine"],
              "languages": ["en:ukrainian", "en:russian"],
              "brands": ["xx:Славія"],
              "categories": ["en:dairies", "en:milks"],
              "nutriments": { "energy-kcal_100g": 53, "proteins_100g": 2.8, "fat_100g": 2.5, "carbohydrates_100g": 4.7 }
            }
          ]
        }
        """;

        string? capturedRequestUri = null;
        var client = CreateClient(req =>
        {
            capturedRequestUri = req.RequestUri?.ToString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        var sut = new OpenFoodFactsAdapter(client);
        var result = await sut.SearchProductsAsync("молоко");

        Assert.NotNull(capturedRequestUri);
        Assert.Contains("/search?q=", capturedRequestUri);
        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.Equal("openfoodfacts:4820006531713", product.ExternalId);
        Assert.Equal("Молоко Славія", product.Name);
        Assert.Equal("dairies", product.Category);
    }

    [Fact]
    public async Task OpenFoodFactsAdapter_RanksUkraineFirstThenEuropeThenOtherCountriesAndPrefersPopulatedMacros()
    {
        const string json = """
        {
          "hits": [
            {
              "code": "0761010842553",
              "product_name": "Canadian Yogurt",
              "product_name_en": "Canadian Yogurt",
              "lang": "en",
              "countries": ["en:canada"],
              "nutriments": { "energy-kcal_100g": 60 }
            },
            {
              "code": "5900512983950",
              "product_name": "Jogurt Naturalny",
              "product_name_en": "Polish Natural Yogurt",
              "lang": "pl",
              "countries": ["en:poland"],
              "nutriments": { "energy-kcal_100g": 62 }
            },
            {
              "code": "4820217632551",
              "product_name": "Йогурт без нутрієнтів",
              "product_name_uk": "Йогурт без нутрієнтів",
              "lang": "uk",
              "countries": ["en:ukraine"],
              "nutriments": {}
            },
            {
              "code": "4820233280781",
              "product_name": "Greek Yogurt",
              "product_name_uk": "Грецький йогурт",
              "lang": "uk",
              "countries": ["en:ukraine"],
              "nutriments": { "energy-kcal_100g": 59, "proteins_100g": 10.0 }
            }
          ]
        }
        """;

        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var sut = new OpenFoodFactsAdapter(client);
        var result = await sut.SearchProductsAsync("yogurt");

        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Value.Count);
        Assert.Equal("openfoodfacts:4820233280781", result.Value[0].ExternalId);
        Assert.Equal("Грецький йогурт", result.Value[0].Name);
        Assert.Equal("openfoodfacts:4820217632551", result.Value[1].ExternalId);
        Assert.Equal("openfoodfacts:5900512983950", result.Value[2].ExternalId);
        Assert.Equal("Polish Natural Yogurt", result.Value[2].Name);
        Assert.Equal("openfoodfacts:0761010842553", result.Value[3].ExternalId);
    }

    [Fact]
    public async Task DataSeeder_PurgeExcludedOpenFoodFactsCache_RemovesOnlyUnreferencedAggressorProducts()
    {
        var dbOptions = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase($"OffCachePurge_{Guid.NewGuid()}")
            .Options;

        await using var context = new NutritionDbContext(dbOptions);

        var ruUnreferenced = new Product
        {
            Name = "RU Milk",
            Calories = 60,
            ExternalId = "openfoodfacts:4601234567890",
            Source = ProductSource.OpenFoodFacts
        };
        var byUnreferenced = new Product
        {
            Name = "BY Milk",
            Calories = 60,
            ExternalId = "openfoodfacts:4811234567890",
            Source = ProductSource.OpenFoodFacts
        };
        var ruReferenced = new Product
        {
            Name = "RU Referenced",
            Calories = 60,
            ExternalId = "openfoodfacts:4651234567890",
            Source = ProductSource.OpenFoodFacts
        };
        var uaProduct = new Product
        {
            Name = "UA Milk",
            Calories = 53,
            ExternalId = "openfoodfacts:4820222760249",
            Source = ProductSource.OpenFoodFacts
        };

        context.Products.AddRange(ruUnreferenced, byUnreferenced, ruReferenced, uaProduct);
        await context.SaveChangesAsync();

        context.FoodDiaryEntries.Add(new FoodDiaryEntry
        {
            UserId = Guid.NewGuid(),
            ProductId = ruReferenced.Id,
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            MealType = MealType.Breakfast,
            WeightGrams = 100
        });
        await context.SaveChangesAsync();

        await DataSeeder.PurgeExcludedOpenFoodFactsCacheAsync(context);

        var remainingIds = await context.Products.Select(p => p.ExternalId).ToListAsync();
        Assert.DoesNotContain("openfoodfacts:4601234567890", remainingIds);
        Assert.DoesNotContain("openfoodfacts:4811234567890", remainingIds);
        Assert.Contains("openfoodfacts:4651234567890", remainingIds);
        Assert.Contains("openfoodfacts:4820222760249", remainingIds);
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        return new HttpClient(new StubHttpMessageHandler(handler))
        {
            BaseAddress = new Uri("https://search.openfoodfacts.org/")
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
