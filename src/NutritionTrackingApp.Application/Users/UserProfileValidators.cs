using FluentValidation;

namespace NutritionTrackingApp.Application.Users;

public class UpdateUserProfileDtoValidator : AbstractValidator<UpdateUserProfileDto>
{
    public UpdateUserProfileDtoValidator()
    {
        RuleFor(x => x.DisplayName)
            .MaximumLength(100).WithMessage("Display name must not exceed 100 characters.")
            .When(x => x.DisplayName is not null);

        RuleFor(x => x.Age)
            .InclusiveBetween(10, 120).WithMessage("Age must be between 10 and 120.")
            .When(x => x.Age.HasValue);

        RuleFor(x => x.Gender)
            .IsInEnum().WithMessage("Gender must be a valid value.")
            .When(x => x.Gender.HasValue);

        RuleFor(x => x.HeightCm)
            .InclusiveBetween(50, 270).WithMessage("Height must be between 50 and 270 cm.")
            .When(x => x.HeightCm.HasValue);

        RuleFor(x => x.WeightKg)
            .InclusiveBetween(20, 400).WithMessage("Weight must be between 20 and 400 kg.")
            .When(x => x.WeightKg.HasValue);

        RuleFor(x => x.ActivityLevel)
            .IsInEnum().WithMessage("Activity level must be a valid value.")
            .When(x => x.ActivityLevel.HasValue);

        RuleFor(x => x.Goal)
            .IsInEnum().WithMessage("Nutrition goal must be a valid value.")
            .When(x => x.Goal.HasValue);

        RuleForEach(x => x.DietaryRestrictions)
            .IsInEnum().WithMessage("Dietary restriction must be a valid value.")
            .When(x => x.DietaryRestrictions is not null);
    }
}

public class UpdateDietaryRestrictionsDtoValidator : AbstractValidator<UpdateDietaryRestrictionsDto>
{
    public UpdateDietaryRestrictionsDtoValidator()
    {
        RuleFor(x => x.DietaryRestrictions)
            .NotNull().WithMessage("Dietary restrictions list is required.");

        RuleForEach(x => x.DietaryRestrictions)
            .IsInEnum().WithMessage("Dietary restriction must be a valid value.")
            .When(x => x.DietaryRestrictions is not null);
    }
}
