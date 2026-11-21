using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.DTOs.NutritionGoals;

public record EvaluateCalorieLimitDto(
    double ConsumedCalories,
    double DailyLimitCalories
);

public record CalorieLimitStatusDto(
    CalorieLimitStatus Status,
    double ConsumedCalories,
    double DailyLimitCalories,
    double PercentageUsed,
    double ExceededByCalories
);
