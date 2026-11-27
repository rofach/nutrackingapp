using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Entities;

namespace NutritionTrackingApp.Infrastructure.Data;

public static class DataSeeder
{
    public static async Task SeedAsync(NutritionDbContext context)
    {
        if (await context.Products.AnyAsync())
            return;

        var sampleProducts = new List<Product>
        {
            new()
            {
                Name = "Oatmeal",
                Category = "Grains",
                Calories = 389,
                ProteinGrams = 16.9,
                FatGrams = 6.9,
                CarbsGrams = 66.3
            },
            new()
            {
                Name = "Chicken Breast",
                Category = "Meat & Poultry",
                Calories = 165,
                ProteinGrams = 31.0,
                FatGrams = 3.6,
                CarbsGrams = 0.0
            },
            new()
            {
                Name = "Greek Yogurt",
                Category = "Dairy",
                Calories = 59,
                ProteinGrams = 10.0,
                FatGrams = 0.4,
                CarbsGrams = 3.6
            }
        };

        await context.Products.AddRangeAsync(sampleProducts);
        await context.SaveChangesAsync();
    }
}
