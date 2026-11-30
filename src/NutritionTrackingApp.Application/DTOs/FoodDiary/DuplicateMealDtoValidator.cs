using FluentValidation;

namespace NutritionTrackingApp.Application.DTOs;

public sealed class DuplicateMealDtoValidator : AbstractValidator<DuplicateMealDto>
{
    public DuplicateMealDtoValidator()
    {
        RuleFor(x => x.SourceDate)
            .NotEqual(default(DateOnly))
            .WithMessage("Source date is required.");

        RuleFor(x => x.TargetDate)
            .NotEqual(default(DateOnly))
            .WithMessage("Target date is required.");

        RuleFor(x => x.SourceMealType)
            .IsInEnum()
            .WithMessage("Source meal type must be Breakfast, Lunch, Dinner or Snack.");

        RuleFor(x => x.TargetMealType)
            .IsInEnum()
            .When(x => x.TargetMealType.HasValue)
            .WithMessage("Target meal type must be Breakfast, Lunch, Dinner or Snack.");

        RuleFor(x => x)
            .Must(x => x.SourceDate != x.TargetDate || (x.TargetMealType ?? x.SourceMealType) != x.SourceMealType)
            .WithName(nameof(DuplicateMealDto.TargetDate))
            .WithMessage("Target date and meal type must differ from source date and meal type.");
    }
}
