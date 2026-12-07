using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NutritionTrackingApp.Application.AiRecommendations;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Products;
using NutritionTrackingApp.Domain.Admin;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Interfaces;
using NutritionTrackingApp.Domain.WaterTracking;
using NutritionTrackingApp.Infrastructure.Admin;
using NutritionTrackingApp.Infrastructure.Ai;
using NutritionTrackingApp.Infrastructure.Analytics;
using NutritionTrackingApp.Infrastructure.Auth;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.ExternalApis;
using NutritionTrackingApp.Infrastructure.Notifications;
using NutritionTrackingApp.Infrastructure.Repositories;
using NutritionTrackingApp.Infrastructure.WaterTracking;

namespace NutritionTrackingApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
        }

        services.AddDbContext<NutritionDbContext>(options =>
        {
            options.UseSqlServer(
                connectionString,
                sqlOptions => sqlOptions.MigrationsAssembly(typeof(NutritionDbContext).Assembly.FullName));
        });

        services.AddDistributedMemoryCache();

        var authOptions = new AuthOptions();
        configuration.GetSection(AuthOptions.SectionName).Bind(authOptions);
        services.AddSingleton(authOptions);

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthProvider, GoogleTokenValidator>();

        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IFoodDiaryRepository, FoodDiaryRepository>();
        services.AddScoped<IWaterIntakeRepository, WaterIntakeRepository>();
        services.AddScoped<IWeightRepository, WeightRepository>();
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<ICalorieAlertNotifier, LoggingCalorieAlertNotifier>();

        var externalOptions = new ExternalFoodApiOptions();
        configuration.GetSection(ExternalFoodApiOptions.SectionName).Bind(externalOptions);
        externalOptions.TimeoutSeconds = Math.Clamp(externalOptions.TimeoutSeconds, 2, 3);
        services.AddSingleton(externalOptions);

        var timeout = TimeSpan.FromSeconds(externalOptions.TimeoutSeconds);

        services.AddHttpClient<SpoonacularApiAdapter>(client =>
        {
            client.BaseAddress = new Uri(EnsureTrailingSlash(externalOptions.Spoonacular.BaseUrl));
            client.Timeout = timeout;
        });

        var openFoodFactsSearchUrl = string.IsNullOrWhiteSpace(externalOptions.OpenFoodFacts.SearchBaseUrl)
            ? externalOptions.OpenFoodFacts.BaseUrl
            : externalOptions.OpenFoodFacts.SearchBaseUrl;

        services.AddHttpClient<OpenFoodFactsAdapter>(client =>
        {
            client.BaseAddress = new Uri(EnsureTrailingSlash(openFoodFactsSearchUrl));
            client.Timeout = timeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd(externalOptions.OpenFoodFacts.UserAgent);
        });

        services.AddScoped<IFoodExternalAdapter, CompositeFoodExternalAdapter>();

        var aiOptions = new AiOptions();
        configuration.GetSection(AiOptions.SectionName).Bind(aiOptions);
        aiOptions.TimeoutSeconds = Math.Clamp(aiOptions.TimeoutSeconds, 5, 120);
        services.AddSingleton(aiOptions);

        services.AddHttpClient<AzureOpenAiClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(aiOptions.TimeoutSeconds);
        });
        services.AddSingleton<MockAiClient>();
        services.AddScoped<IAiClient, RoutingAiClient>();

        return services;
    }

    private static string EnsureTrailingSlash(string url) =>
        url.EndsWith('/') ? url : $"{url}/";
}
