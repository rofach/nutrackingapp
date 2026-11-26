using FluentValidation;

namespace NutritionTrackingApp.Application.DTOs.Recipes;

public class SearchRecipesByIngredientsQueryDtoValidator : AbstractValidator<SearchRecipesByIngredientsQueryDto>
{
    public SearchRecipesByIngredientsQueryDtoValidator()
    {
        RuleFor(x => x.Ingredients)
            .NotEmpty().WithMessage("At least one ingredient is required.")
            .Must(HasAtLeastOneValidIngredient).WithMessage("At least one non-empty ingredient is required.");

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 20).WithMessage("Limit must be between 1 and 20.");
    }

    private static bool HasAtLeastOneValidIngredient(string? ingredients)
    {
        if (string.IsNullOrWhiteSpace(ingredients))
            return false;

        return ingredients
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(i => !string.IsNullOrWhiteSpace(i));
    }
}
