using NutritionTrackingApp.Domain.Entities;

namespace NutritionTrackingApp.Domain.Analytics;

public class WeightEntry : BaseEntity
{
    public Guid UserId { get; set; }
    public DateOnly Date { get; set; }
    public double WeightKg { get; set; }
    public string? Note { get; set; }
}
