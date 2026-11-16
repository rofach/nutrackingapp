using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.DTOs.NutritionGoals;

public record CalculateNutritionGoalDto(
    Gender Gender,
    int Age,
    double WeightKg,
    double HeightCm,
    ActivityLevel ActivityLevel,
    NutritionGoal Goal
);

public record NutritionGoalResultDto(
    double Bmr,
    double Tdee,
    double TargetCalories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams
);
