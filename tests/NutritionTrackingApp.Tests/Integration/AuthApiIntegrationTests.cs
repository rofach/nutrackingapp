using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Users;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.Data;

namespace NutritionTrackingApp.Tests.Integration;

public class AuthApiIntegrationTests : IClassFixture<AuthApiIntegrationTests.TestApiFactory>
{
    private readonly TestApiFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public AuthApiIntegrationTests(TestApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ProtectedEndpoints_WithoutToken_Return401Unauthorized()
    {
        using var client = _factory.CreateClient();

        var productsResponse = await client.GetAsync("/api/v1/products");
        var profileResponse = await client.GetAsync("/api/v1/profile");
        var diaryResponse = await client.PostAsJsonAsync("/api/v1/food-diary/entries", new
        {
            productId = Guid.NewGuid(),
            date = "2026-11-27",
            mealType = "Breakfast",
            weightGrams = 100
        });
        var healthResponse = await client.GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.Unauthorized, productsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, profileResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, diaryResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);
    }

    [Fact]
    public async Task RegisterAndAccessProfileAndProducts_SucceedsWithDefault2000Calories()
    {
        using var client = _factory.CreateClient();

        var registerResponse = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequestDto($"u-{Guid.NewGuid():N}@example.com", "Password1", "Test User"));

        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
        var auth = await registerResponse.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(auth);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var profileResponse = await client.GetAsync("/api/v1/profile");
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);
        var profile = await profileResponse.Content.ReadFromJsonAsync<UserProfileDto>(JsonOptions);
        Assert.Equal(2000, profile!.DailyCalorieTarget);
        Assert.True(profile.IsDefaultCalorieTarget);

        var productsResponse = await client.GetAsync("/api/v1/products");
        Assert.Equal(HttpStatusCode.OK, productsResponse.StatusCode);
    }

    [Fact]
    public async Task GoogleLoginEndpoint_ValidToken_CreatesAccountAndReturnsJwt()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/google",
            new GoogleLoginRequestDto("valid-google-id-token"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(auth);
        Assert.Equal("google.oauth@example.com", auth!.User.Email);
    }

    [Fact]
    public async Task CrossUserDiaryDelete_Returns403Forbidden()
    {
        using var userAClient = _factory.CreateClient();
        using var userBClient = _factory.CreateClient();

        var authA = await RegisterAndAuthenticateAsync(userAClient, $"a-{Guid.NewGuid():N}@example.com");
        await RegisterAndAuthenticateAsync(userBClient, $"b-{Guid.NewGuid():N}@example.com");

        var products = await userAClient.GetFromJsonAsync<List<ProductDto>>("/api/v1/products", JsonOptions);
        Assert.NotNull(products);
        Assert.NotEmpty(products!);

        var createEntryResponse = await userAClient.PostAsJsonAsync("/api/v1/food-diary/entries",
            new CreateFoodDiaryEntryDto(products[0].Id, new DateOnly(2026, 11, 27), MealType.Lunch, 150));
        Assert.Equal(HttpStatusCode.Created, createEntryResponse.StatusCode);
        var entry = await createEntryResponse.Content.ReadFromJsonAsync<FoodDiaryEntryResponseDto>(JsonOptions);

        var deleteByOtherUser = await userBClient.DeleteAsync($"/api/v1/food-diary/entries/{entry!.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, deleteByOtherUser.StatusCode);
    }

    [Fact]
    public async Task GetFoodDiaryEntries_SupportsDateAndRangeQueries_ValidatesRange_AndIsolatesUsers()
    {
        using var userAClient = _factory.CreateClient();
        using var userBClient = _factory.CreateClient();

        await RegisterAndAuthenticateAsync(userAClient, $"diary-a-{Guid.NewGuid():N}@example.com");
        await RegisterAndAuthenticateAsync(userBClient, $"diary-b-{Guid.NewGuid():N}@example.com");

        var products = await userAClient.GetFromJsonAsync<List<ProductDto>>("/api/v1/products", JsonOptions);
        Assert.NotNull(products);
        Assert.NotEmpty(products!);

        var day1 = new DateOnly(2026, 11, 27);
        var day2 = new DateOnly(2026, 11, 28);

        var createADay1 = await userAClient.PostAsJsonAsync("/api/v1/food-diary/entries",
            new CreateFoodDiaryEntryDto(products[0].Id, day1, MealType.Breakfast, 100));
        Assert.Equal(HttpStatusCode.Created, createADay1.StatusCode);

        var createADay2 = await userAClient.PostAsJsonAsync("/api/v1/food-diary/entries",
            new CreateFoodDiaryEntryDto(products[0].Id, day2, MealType.Dinner, 200));
        Assert.Equal(HttpStatusCode.Created, createADay2.StatusCode);

        var createBDay1 = await userBClient.PostAsJsonAsync("/api/v1/food-diary/entries",
            new CreateFoodDiaryEntryDto(products[0].Id, day1, MealType.Lunch, 300));
        Assert.Equal(HttpStatusCode.Created, createBDay1.StatusCode);

        var userADay1Entries = await userAClient.GetFromJsonAsync<List<FoodDiaryEntryResponseDto>>(
            "/api/v1/food-diary/entries?date=2026-11-27", JsonOptions);
        var singleEntryA = Assert.Single(userADay1Entries!);
        Assert.Equal(day1, singleEntryA.Date);
        Assert.Equal(MealType.Breakfast, singleEntryA.MealType);
        Assert.Equal(100, singleEntryA.WeightGrams);

        var userBDay1Entries = await userBClient.GetFromJsonAsync<List<FoodDiaryEntryResponseDto>>(
            "/api/v1/food-diary/entries?date=2026-11-27", JsonOptions);
        var singleEntryB = Assert.Single(userBDay1Entries!);
        Assert.Equal(MealType.Lunch, singleEntryB.MealType);
        Assert.Equal(300, singleEntryB.WeightGrams);

        var userARangeEntries = await userAClient.GetFromJsonAsync<List<FoodDiaryEntryResponseDto>>(
            "/api/v1/food-diary/entries?from=2026-11-27&to=2026-11-28", JsonOptions);
        Assert.Equal(2, userARangeEntries!.Count);

        var invalidRangeResponse = await userAClient.GetAsync("/api/v1/food-diary/entries?from=2026-11-29&to=2026-11-27");
        Assert.Equal(HttpStatusCode.BadRequest, invalidRangeResponse.StatusCode);
    }

    [Fact]
    public async Task ModerationEndpoint_AllowsModeratorAndForbidsRegularUser()
    {
        using var userClient = _factory.CreateClient();
        await RegisterAndAuthenticateAsync(userClient, $"regular-{Guid.NewGuid():N}@example.com");

        var userResponse = await userClient.GetAsync("/api/v1/auth/moderation/status");
        Assert.Equal(HttpStatusCode.Forbidden, userResponse.StatusCode);

        string moderatorToken;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NutritionDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
            var mod = new User
            {
                Email = $"mod-{Guid.NewGuid():N}@example.com",
                NormalizedEmail = $"MOD-{Guid.NewGuid():N}@EXAMPLE.COM",
                Role = UserRole.Moderator,
                Profile = new UserProfile()
            };
            mod.Profile.UserId = mod.Id;
            db.Users.Add(mod);
            await db.SaveChangesAsync();
            moderatorToken = jwt.GenerateToken(mod).AccessToken;
        }

        using var modClient = _factory.CreateClient();
        modClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", moderatorToken);

        var modResponse = await modClient.GetAsync("/api/v1/auth/moderation/status");
        Assert.Equal(HttpStatusCode.OK, modResponse.StatusCode);
    }

    [Fact]
    public async Task DietaryRestrictions_MarkAndFilterProductsInCatalogSearch()
    {
        using var client = _factory.CreateClient();
        await RegisterAndAuthenticateAsync(client, $"diet-{Guid.NewGuid():N}@example.com");

        var updateRestrictions = await client.PutAsJsonAsync(
            "/api/v1/profile/dietary-restrictions",
            new UpdateDietaryRestrictionsDto(new[] { DietaryRestriction.LactoseFree }));
        Assert.Equal(HttpStatusCode.OK, updateRestrictions.StatusCode);

        var marked = await client.GetFromJsonAsync<List<ProductDto>>("/api/v1/products", JsonOptions);
        var yogurt = Assert.Single(marked!, p => p.Name == "Greek Yogurt");
        Assert.True(yogurt.IsRestricted);
        Assert.Contains(DietaryRestriction.LactoseFree, yogurt.MatchedRestrictions!);

        var filtered = await client.GetFromJsonAsync<List<ProductDto>>("/api/v1/products?excludeRestricted=true", JsonOptions);
        Assert.DoesNotContain(filtered!, p => p.Name == "Greek Yogurt");
    }

    [Fact]
    public async Task DeleteAccount_Gdpr_RemovesAccountAndData()
    {
        using var client = _factory.CreateClient();
        await RegisterAndAuthenticateAsync(client, $"del-{Guid.NewGuid():N}@example.com");

        var deleteResponse = await client.DeleteAsync("/api/v1/auth/account");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var profileAfterDelete = await client.GetAsync("/api/v1/profile");
        Assert.Equal(HttpStatusCode.NotFound, profileAfterDelete.StatusCode);
    }

    private static async Task<AuthResponseDto> RegisterAndAuthenticateAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequestDto(email, "Password1", "Test User"));
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return auth;
    }

    public class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = $"AuthApiIntegration_{Guid.NewGuid():N}";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:Jwt:SecretKey"] = "INTEGRATION_TEST_SECRET_KEY_AT_LEAST_32_CHARS!",
                    ["Auth:Jwt:Issuer"] = "NutritionTrackingApp",
                    ["Auth:Jwt:Audience"] = "NutritionTrackingApp.Client",
                    ["Auth:Jwt:ExpirationMinutes"] = "60"
                });
            });

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<NutritionDbContext>>();
                services.RemoveAll<DbContextOptions<NutritionDbContext>>();
                services.RemoveAll<NutritionDbContext>();
                services.AddDbContext<NutritionDbContext>(options =>
                    options.UseInMemoryDatabase(_dbName));

                var authProviderMock = new Mock<IAuthProvider>();
                authProviderMock
                    .Setup(p => p.ValidateIdTokenAsync("valid-google-id-token", It.IsAny<CancellationToken>()))
                    .ReturnsAsync(Result.Success(new ExternalUserInfo("Google", "google-sub-integration", "google.oauth@example.com", "Google OAuth User")));

                services.RemoveAll<IAuthProvider>();
                services.AddSingleton(authProviderMock.Object);
            });
        }
    }
}
