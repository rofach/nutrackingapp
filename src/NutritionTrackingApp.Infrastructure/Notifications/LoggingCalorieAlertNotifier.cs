using Microsoft.Extensions.Logging;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Infrastructure.Notifications;

public sealed class LoggingCalorieAlertNotifier : ICalorieAlertNotifier
{
    private readonly ILogger<LoggingCalorieAlertNotifier> _logger;

    public LoggingCalorieAlertNotifier(ILogger<LoggingCalorieAlertNotifier> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public CalorieAlertNotificationResult Notify(CalorieLimitAlert alert)
    {
        ArgumentNullException.ThrowIfNull(alert);

        _logger.LogInformation(
            "Calorie limit alert triggered for {Date}: Status={Status}, Consumed={ConsumedCalories}/{DailyLimitCalories} ({PercentageUsed}%)",
            alert.Date,
            alert.Status,
            alert.ConsumedCalories,
            alert.DailyLimitCalories,
            alert.PercentageUsed);

        return new CalorieAlertNotificationResult(true, "Alert logged.");
    }
}
