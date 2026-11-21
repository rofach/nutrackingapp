using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Application.Services.NutritionGoals;

public interface ICalorieLimitMonitor
{
    Result<CalorieLimitStatusDto> Evaluate(EvaluateCalorieLimitDto dto);
}

public class CalorieLimitMonitor : ICalorieLimitMonitor
{
    public Result<CalorieLimitStatusDto> Evaluate(EvaluateCalorieLimitDto dto)
    {
        throw new NotImplementedException();
    }
}
