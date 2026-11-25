using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Domain.Interfaces;

public sealed record CalorieLimitAlert(
    DateOnly Date,
    CalorieLimitStatus Status,
    double ConsumedCalories,
    double DailyLimitCalories,
    double PercentageUsed,
    double ExceededByCalories
);

public sealed record CalorieAlertNotificationResult(
    bool IsSent,
    string? Message = null
);

public interface ICalorieAlertNotifier
{
    CalorieAlertNotificationResult Notify(CalorieLimitAlert alert);
}
