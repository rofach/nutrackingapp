using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NutritionTrackingApp.Domain.Interfaces;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.Notifications;
using NutritionTrackingApp.Infrastructure.Repositories;

namespace NutritionTrackingApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<NutritionDbContext>(options =>
        {
            options.UseInMemoryDatabase("NutritionTrackingDb");
        });

        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IFoodDiaryRepository, FoodDiaryRepository>();
        services.AddScoped<ICalorieAlertNotifier, LoggingCalorieAlertNotifier>();

        return services;
    }
}
