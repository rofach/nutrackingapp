using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Domain.Entities;

public class Product : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public double Calories { get; set; }
    public double ProteinGrams { get; set; }
    public double FatGrams { get; set; }
    public double CarbsGrams { get; set; }
    public string? ExternalId { get; set; }
    public ProductSource Source { get; set; } = ProductSource.Local;
    public Guid? CreatedByUserId { get; set; }
    public List<DietaryRestriction> RestrictedFor { get; set; } = new();
    public string? Brand { get; set; }
    public string? IngredientsText { get; set; }
    public List<string> Allergens { get; set; } = new();
    public List<string> Traces { get; set; } = new();
    public string? ImageUrl { get; set; }
    public ProductMicronutrients? Micronutrients { get; set; }
}
