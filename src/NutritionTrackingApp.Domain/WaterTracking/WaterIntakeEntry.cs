using NutritionTrackingApp.Domain.Entities;

namespace NutritionTrackingApp.Domain.WaterTracking;

public class WaterIntakeEntry : BaseEntity
{
    public Guid UserId { get; set; }
    public int AmountMl { get; set; }
    public DateOnly Date { get; set; }
    public DateTime ConsumedAt { get; set; } = DateTime.UtcNow;
}
