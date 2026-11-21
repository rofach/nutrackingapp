using FluentValidation;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Services.NutritionGoals;

public interface ICalorieLimitMonitor
{
    Result<CalorieLimitStatusDto> Evaluate(EvaluateCalorieLimitDto dto);
}

public class CalorieLimitMonitor : ICalorieLimitMonitor
{
    private const double WarningThreshold = 0.8;
    private const int RoundingPrecision = 2;

    private readonly IValidator<EvaluateCalorieLimitDto> _validator;

    public CalorieLimitMonitor(IValidator<EvaluateCalorieLimitDto> validator)
    {
        _validator = validator;
    }

    public Result<CalorieLimitStatusDto> Evaluate(EvaluateCalorieLimitDto dto)
    {
        var validationResult = _validator.Validate(dto);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            var errorCode = !string.IsNullOrWhiteSpace(firstError.ErrorCode)
                ? firstError.ErrorCode
                : firstError.PropertyName;

            return Result.Failure<CalorieLimitStatusDto>(Error.Validation(errorCode, firstError.ErrorMessage));
        }

        var status = DetermineStatus(dto.ConsumedCalories, dto.DailyLimitCalories);
        var percentageUsed = Math.Round((dto.ConsumedCalories / dto.DailyLimitCalories) * 100.0, RoundingPrecision);
        var exceededBy = Math.Round(Math.Max(0.0, dto.ConsumedCalories - dto.DailyLimitCalories), RoundingPrecision);

        return Result.Success(new CalorieLimitStatusDto(
            status,
            dto.ConsumedCalories,
            dto.DailyLimitCalories,
            percentageUsed,
            exceededBy));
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
}
