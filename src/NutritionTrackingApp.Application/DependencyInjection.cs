using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NutritionTrackingApp.Application.Services;

namespace NutritionTrackingApp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IProductService, ProductService>();

        // Automatically register all FluentValidation validators from this assembly
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        return services;
    }
}
