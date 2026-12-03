using FluentValidation;

namespace NutritionTrackingApp.Application.DTOs;

public class UpdateFoodDiaryEntryDtoValidator : AbstractValidator<UpdateFoodDiaryEntryDto>
{
    public UpdateFoodDiaryEntryDtoValidator()
    {
        RuleFor(x => x.ProductId)
            .NotEqual(Guid.Empty).WithMessage("Product ID is required.");

        RuleFor(x => x.Date)
            .NotEqual(default(DateOnly)).WithMessage("Date is required.");

        RuleFor(x => x.MealType)
            .IsInEnum().WithMessage("Meal type must be Breakfast, Lunch, Dinner or Snack.");

        RuleFor(x => x.WeightGrams)
            .GreaterThan(0).WithMessage("Weight must be greater than 0.")
            .LessThanOrEqualTo(10000).WithMessage("Weight cannot exceed 10000 grams.");
    }
}
