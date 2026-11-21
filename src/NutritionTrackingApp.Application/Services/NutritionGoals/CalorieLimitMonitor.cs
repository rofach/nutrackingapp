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
    public Result<CalorieLimitStatusDto> Evaluate(EvaluateCalorieLimitDto dto)
    {
        CalorieLimitStatus status;
        if (dto.ConsumedCalories > dto.DailyLimitCalories)
        {
            status = CalorieLimitStatus.Exceeded;
        }
        else if (dto.ConsumedCalories >= dto.DailyLimitCalories * 0.8)
        {
            status = CalorieLimitStatus.Warning;
        }
        else
        {
            status = CalorieLimitStatus.Normal;
        }

        var percentageUsed = Math.Round((dto.ConsumedCalories / dto.DailyLimitCalories) * 100.0, 2);
        var exceededBy = dto.ConsumedCalories > dto.DailyLimitCalories
            ? Math.Round(dto.ConsumedCalories - dto.DailyLimitCalories, 2)
            : 0.0;

        return Result.Success(new CalorieLimitStatusDto(
            status,
            dto.ConsumedCalories,
            dto.DailyLimitCalories,
            percentageUsed,
            exceededBy));
    }
}
