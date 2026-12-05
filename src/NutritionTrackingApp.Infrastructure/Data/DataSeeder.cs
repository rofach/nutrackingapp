using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Infrastructure.Data;

public static class DataSeeder
{
    public static async Task SeedAsync(NutritionDbContext context)
    {
        await PurgeExcludedOpenFoodFactsCacheAsync(context);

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
                CarbsGrams = 66.3,
                RestrictedFor = new List<DietaryRestriction> { DietaryRestriction.GlutenFree }
            },
            new()
            {
                Name = "Chicken Breast",
                Category = "Meat & Poultry",
                Calories = 165,
                ProteinGrams = 31.0,
                FatGrams = 3.6,
                CarbsGrams = 0.0,
                RestrictedFor = new List<DietaryRestriction> { DietaryRestriction.Vegan, DietaryRestriction.Vegetarian }
            },
            new()
            {
                Name = "Greek Yogurt",
                Category = "Dairy",
                Calories = 59,
                ProteinGrams = 10.0,
                FatGrams = 0.4,
                CarbsGrams = 3.6,
                RestrictedFor = new List<DietaryRestriction> { DietaryRestriction.LactoseFree, DietaryRestriction.Vegan }
            }
        };

        await context.Products.AddRangeAsync(sampleProducts);
        await context.SaveChangesAsync();
    }

    public static async Task PurgeExcludedOpenFoodFactsCacheAsync(NutritionDbContext context)
    {
        var excludedCandidates = await context.Products
            .Where(p =>
                p.Source == ProductSource.OpenFoodFacts &&
                p.CreatedByUserId == null &&
                p.ExternalId != null &&
                (p.ExternalId.StartsWith("openfoodfacts:46") ||
                 p.ExternalId.StartsWith("openfoodfacts:481")))
            .ToListAsync();

        if (excludedCandidates.Count == 0)
            return;

        var candidateIds = excludedCandidates.Select(p => p.Id).ToList();
        var referencedIds = await context.FoodDiaryEntries
            .Where(e => candidateIds.Contains(e.ProductId))
            .Select(e => e.ProductId)
            .Distinct()
            .ToListAsync();

        var referencedSet = referencedIds.ToHashSet();
        var toDelete = excludedCandidates.Where(p => !referencedSet.Contains(p.Id)).ToList();

        if (toDelete.Count == 0)
            return;

        context.Products.RemoveRange(toDelete);
        await context.SaveChangesAsync();
    }
}
