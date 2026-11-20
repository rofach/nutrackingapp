using FluentValidation;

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
            .InclusiveBetween(10, 120)
            .WithErrorCode("InvalidAge")
            .WithMessage("Age must be between 10 and 120.");

        RuleFor(x => x.WeightKg)
            .GreaterThan(0)
            .WithErrorCode("InvalidWeight")
            .WithMessage("Weight must be greater than 0.")
            .LessThanOrEqualTo(400)
            .WithErrorCode("InvalidWeight")
            .WithMessage("Weight must be at most 400 kg.");

        RuleFor(x => x.HeightCm)
            .GreaterThanOrEqualTo(50)
            .WithErrorCode("InvalidHeight")
            .WithMessage("Height must be at least 50 cm.")
            .LessThanOrEqualTo(260)
            .WithErrorCode("InvalidHeight")
            .WithMessage("Height must be at most 260 cm.");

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
