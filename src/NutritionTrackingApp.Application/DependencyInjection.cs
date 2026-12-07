using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NutritionTrackingApp.Application.Admin;
using NutritionTrackingApp.Application.AiRecommendations;
using NutritionTrackingApp.Application.Analytics;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Application.Services.FoodDiary;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Application.Services.Recipes;
using NutritionTrackingApp.Application.Users;
using NutritionTrackingApp.Application.WaterTracking;

namespace NutritionTrackingApp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserProfileService, UserProfileService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<INutritionGoalService, NutritionGoalService>();
        services.AddScoped<IFoodDiaryService, FoodDiaryService>();
        services.AddScoped<ICalorieLimitMonitor, CalorieLimitMonitor>();
        services.AddScoped<IRecipeService, RecipeService>();
        services.AddScoped<IWaterTrackingService, WaterTrackingService>();
        services.AddScoped<IWeightTrackingService, WeightTrackingService>();
        services.AddScoped<IMetabolicSafetyEvaluator, MetabolicSafetyEvaluator>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddSingleton<IPromptInjectionGuard, PromptInjectionGuard>();
        services.AddScoped<IAiRecommendationService, AiRecommendationService>();
        services.AddScoped<IAdminService, AdminService>();

        // Automatically register all FluentValidation validators from this assembly
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        return services;
    }
}
