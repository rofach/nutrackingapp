using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Application.Services.FoodDiary;
using NutritionTrackingApp.Application.Services.NutritionGoals;

namespace NutritionTrackingApp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<INutritionGoalService, NutritionGoalService>();
        services.AddScoped<IFoodDiaryService, FoodDiaryService>();
        services.AddScoped<ICalorieLimitMonitor, CalorieLimitMonitor>();

        // Automatically register all FluentValidation validators from this assembly
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        return services;
    }
}
