using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Domain.Entities;

public class UserProfile : BaseEntity
{
    public const double DefaultDailyCalorieTarget = 2000.0;

    public Guid UserId { get; set; }
    public User? User { get; set; }

    public int? Age { get; set; }
    public Gender? Gender { get; set; }
    public double? HeightCm { get; set; }
    public double? WeightKg { get; set; }
    public ActivityLevel? ActivityLevel { get; set; }
    public NutritionGoal? Goal { get; set; }

    public double DailyCalorieTarget { get; set; } = DefaultDailyCalorieTarget;
    public double? ProteinGrams { get; set; }
    public double? FatGrams { get; set; }
    public double? CarbsGrams { get; set; }
    public bool IsDefaultCalorieTarget { get; set; } = true;

    public List<DietaryRestriction> DietaryRestrictions { get; set; } = new();
}
