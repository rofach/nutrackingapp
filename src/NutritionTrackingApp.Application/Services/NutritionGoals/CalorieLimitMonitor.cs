using System.Collections.Concurrent;
using FluentValidation;
using FluentValidation.Results;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Application.Services.NutritionGoals;

public interface ICalorieLimitMonitor
{
    Result<CalorieLimitStatusDto> Evaluate(EvaluateCalorieLimitDto dto);
}

public class CalorieLimitMonitor : ICalorieLimitMonitor
{
    private const double WarningThreshold = 0.8;
    private const int RoundingPrecision = 2;
    private const string AlertDeliveryFailedMessage = "Alert notification delivery failed.";

    private readonly IValidator<EvaluateCalorieLimitDto> _validator;
    private readonly ICalorieAlertNotifier _alertNotifier;
    private readonly ConcurrentDictionary<DateOnly, byte> _notifiedDates = new();

    public CalorieLimitMonitor(
        IValidator<EvaluateCalorieLimitDto> validator,
        ICalorieAlertNotifier alertNotifier)
    {
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _alertNotifier = alertNotifier ?? throw new ArgumentNullException(nameof(alertNotifier));
    }

    public Result<CalorieLimitStatusDto> Evaluate(EvaluateCalorieLimitDto dto)
    {
        var validationResult = _validator.Validate(dto);
        if (!validationResult.IsValid)
        {
            return Result.Failure<CalorieLimitStatusDto>(MapValidationError(validationResult));
        }

        var status = DetermineStatus(dto.ConsumedCalories, dto.DailyLimitCalories);
        var percentageUsed = CalculatePercentageUsed(dto.ConsumedCalories, dto.DailyLimitCalories);
        var exceededBy = CalculateExceededBy(dto.ConsumedCalories, dto.DailyLimitCalories);
        var evaluationDate = dto.Date ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var (alertSent, alertMessage) = TrySendAlert(
            evaluationDate,
            status,
            dto.ConsumedCalories,
            dto.DailyLimitCalories,
            percentageUsed,
            exceededBy);

        return Result.Success(new CalorieLimitStatusDto(
            status,
            dto.ConsumedCalories,
            dto.DailyLimitCalories,
            percentageUsed,
            exceededBy,
            alertSent,
            alertMessage));
    }

    private (bool AlertSent, string? AlertMessage) TrySendAlert(
        DateOnly date,
        CalorieLimitStatus status,
        double consumedCalories,
        double dailyLimitCalories,
        double percentageUsed,
        double exceededBy)
    {
        if (status == CalorieLimitStatus.Normal || _notifiedDates.ContainsKey(date))
        {
            return (false, null);
        }

        var alert = new CalorieLimitAlert(
            date,
            status,
            consumedCalories,
            dailyLimitCalories,
            percentageUsed,
            exceededBy);

        try
        {
            var response = _alertNotifier.Notify(alert);
            if (response is { IsSent: true })
            {
                _notifiedDates.TryAdd(date, 0);
                return (true, response.Message);
            }

            return (false, response?.Message);
        }
        catch (Exception)
        {
            return (false, AlertDeliveryFailedMessage);
        }
    }

    private static Error MapValidationError(ValidationResult validationResult)
    {
        var firstError = validationResult.Errors[0];
        var errorCode = !string.IsNullOrWhiteSpace(firstError.ErrorCode)
            ? firstError.ErrorCode
            : firstError.PropertyName;

        return Error.Validation(errorCode, firstError.ErrorMessage);
    }

    private static CalorieLimitStatus DetermineStatus(double consumedCalories, double dailyLimitCalories)
    {
        if (consumedCalories > dailyLimitCalories)
        {
            return CalorieLimitStatus.Exceeded;
        }

        if (consumedCalories >= dailyLimitCalories * WarningThreshold)
        {
            return CalorieLimitStatus.Warning;
        }

        return CalorieLimitStatus.Normal;
    }

    private static double CalculatePercentageUsed(double consumedCalories, double dailyLimitCalories) =>
        Math.Round((consumedCalories / dailyLimitCalories) * 100.0, RoundingPrecision);

    private static double CalculateExceededBy(double consumedCalories, double dailyLimitCalories) =>
        Math.Round(Math.Max(0.0, consumedCalories - dailyLimitCalories), RoundingPrecision);
}
