using FluentValidation;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Application.DTOs.NutritionGoals;

public class CalculateNutritionGoalDtoValidator : AbstractValidator<CalculateNutritionGoalDto>
{
    public CalculateNutritionGoalDtoValidator()
    {
        RuleFor(x => x.Gender)
            .IsInEnum()
            .WithErrorCode("InvalidGender")
            .WithMessage("Gender must be either 'Male' or 'Female'.");

        RuleFor(x => x.Age)
            .InclusiveBetween(AnthropometryConstants.MinAge, AnthropometryConstants.MaxAge)
            .WithErrorCode("InvalidAge")
            .WithMessage($"Age must be between {AnthropometryConstants.MinAge} and {AnthropometryConstants.MaxAge}.");

        RuleFor(x => x.WeightKg)
            .GreaterThanOrEqualTo(AnthropometryConstants.MinWeightKg)
            .WithErrorCode("InvalidWeight")
            .WithMessage($"Weight must be at least {AnthropometryConstants.MinWeightKg} kg.")
            .LessThanOrEqualTo(AnthropometryConstants.MaxWeightKg)
            .WithErrorCode("InvalidWeight")
            .WithMessage($"Weight must be at most {AnthropometryConstants.MaxWeightKg} kg.");

        RuleFor(x => x.HeightCm)
            .GreaterThanOrEqualTo(AnthropometryConstants.MinHeightCm)
            .WithErrorCode("InvalidHeight")
            .WithMessage($"Height must be at least {AnthropometryConstants.MinHeightCm} cm.")
            .LessThanOrEqualTo(AnthropometryConstants.MaxHeightCm)
            .WithErrorCode("InvalidHeight")
            .WithMessage($"Height must be at most {AnthropometryConstants.MaxHeightCm} cm.");

        RuleFor(x => x.ActivityLevel)
            .IsInEnum()
            .WithErrorCode("InvalidActivityLevel")
            .WithMessage("Activity level is not valid.");

        RuleFor(x => x.Goal)
            .IsInEnum()
            .WithErrorCode("InvalidGoal")
            .WithMessage("Goal is not valid.");
    }
}
