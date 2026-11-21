using FluentValidation;

namespace NutritionTrackingApp.Application.DTOs.NutritionGoals;

public class EvaluateCalorieLimitDtoValidator : AbstractValidator<EvaluateCalorieLimitDto>
{
    public EvaluateCalorieLimitDtoValidator()
    {
        RuleFor(x => x.DailyLimitCalories)
            .GreaterThan(0)
            .WithErrorCode("InvalidDailyLimit")
            .WithMessage("Ліміт повинен бути більше нуля");

        RuleFor(x => x.ConsumedCalories)
            .GreaterThanOrEqualTo(0)
            .WithErrorCode("InvalidConsumedCalories")
            .WithMessage("Спожиті калорії не можуть бути від'ємними");
    }
}
