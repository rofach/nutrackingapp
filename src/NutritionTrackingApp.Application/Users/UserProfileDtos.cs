using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Users;

public record UserProfileDto(
    Guid UserId,
    string Email,
    string? DisplayName,
    UserRole Role,
    int? Age,
    Gender? Gender,
    double? HeightCm,
    double? WeightKg,
    ActivityLevel? ActivityLevel,
    NutritionGoal? Goal,
    double DailyCalorieTarget,
    double? ProteinGrams,
    double? FatGrams,
    double? CarbsGrams,
    bool IsDefaultCalorieTarget,
    IReadOnlyList<DietaryRestriction> DietaryRestrictions
);

public record UpdateUserProfileDto(
    string? DisplayName,
    int? Age,
    Gender? Gender,
    double? HeightCm,
    double? WeightKg,
    ActivityLevel? ActivityLevel,
    NutritionGoal? Goal,
    IReadOnlyList<DietaryRestriction>? DietaryRestrictions = null
);

public record UpdateDietaryRestrictionsDto(
    IReadOnlyList<DietaryRestriction> DietaryRestrictions
);
