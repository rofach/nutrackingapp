using FluentValidation;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Services.NutritionGoals;

public interface INutritionGoalService
{
    Task<Result<NutritionGoalResultDto>> CalculateGoalsAsync(CalculateNutritionGoalDto dto, CancellationToken cancellationToken = default);
}

public class NutritionGoalService : INutritionGoalService
{
    private readonly IValidator<CalculateNutritionGoalDto> _validator;

    public NutritionGoalService(IValidator<CalculateNutritionGoalDto> validator)
    {
        _validator = validator;
    }

    public async Task<Result<NutritionGoalResultDto>> CalculateGoalsAsync(CalculateNutritionGoalDto dto, CancellationToken cancellationToken = default)
    {
        var validationResult = await _validator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            var errorCode = !string.IsNullOrWhiteSpace(firstError.ErrorCode) ? firstError.ErrorCode : firstError.PropertyName;
            return Result.Failure<NutritionGoalResultDto>(Error.Validation(errorCode, firstError.ErrorMessage));
        }

        double bmr = dto.Gender switch
        {
            Gender.Male => 10.0 * dto.WeightKg + 6.25 * dto.HeightCm - 5.0 * dto.Age + 5.0,
            Gender.Female => 10.0 * dto.WeightKg + 6.25 * dto.HeightCm - 5.0 * dto.Age - 161.0,
            _ => throw new ArgumentOutOfRangeException(nameof(dto.Gender), "Unsupported gender")
        };
        bmr = Math.Round(bmr, 2);

        double multiplier = dto.ActivityLevel switch
        {
            ActivityLevel.Sedentary => 1.2,
            ActivityLevel.LightlyActive => 1.375,
            ActivityLevel.ModeratelyActive => 1.55,
            ActivityLevel.VeryActive => 1.725,
            ActivityLevel.ExtraActive => 1.9,
            _ => throw new ArgumentOutOfRangeException(nameof(dto.ActivityLevel), "Unsupported activity level")
        };

        double tdee = Math.Round(bmr * multiplier, 1);

        double targetCalories = dto.Goal switch
        {
            NutritionGoal.WeightLoss => Math.Max(tdee - 500.0, 1200.0),
            NutritionGoal.Maintenance => tdee,
            NutritionGoal.WeightGain => tdee + 300.0,
            _ => throw new ArgumentOutOfRangeException(nameof(dto.Goal), "Unsupported nutrition goal")
        };
        targetCalories = Math.Round(targetCalories, 1);

        double proteinGrams = Math.Round(2.0 * dto.WeightKg, 1);
        double fatGrams = Math.Round(0.25 * targetCalories / 9.0, 1);
        double carbsGrams = Math.Round(Math.Max(0, (targetCalories - (proteinGrams * 4.0) - (fatGrams * 9.0)) / 4.0), 1);

        var resultDto = new NutritionGoalResultDto(
            bmr,
            tdee,
            targetCalories,
            proteinGrams,
            fatGrams,
            carbsGrams
        );

        return Result.Success(resultDto);
    }
}
