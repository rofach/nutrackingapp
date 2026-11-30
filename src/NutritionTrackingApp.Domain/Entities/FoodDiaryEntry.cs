using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Domain.Entities;

public class FoodDiaryEntry : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public MealType MealType { get; set; }
    public double WeightGrams { get; set; }
    public double Calories { get; set; }
    public double ProteinGrams { get; set; }
    public double FatGrams { get; set; }
    public double CarbsGrams { get; set; }
}
