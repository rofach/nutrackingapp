using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.DTOs.NutritionGoals;

public record EvaluateCalorieLimitDto(
    double ConsumedCalories,
    double DailyLimitCalories,
    DateOnly? Date = null
);

public record CalorieLimitStatusDto(
    CalorieLimitStatus Status,
    double ConsumedCalories,
    double DailyLimitCalories,
    double PercentageUsed,
    double ExceededByCalories,
    bool AlertSent = false,
    string? AlertMessage = null
);
