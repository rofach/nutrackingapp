using FluentValidation;

namespace NutritionTrackingApp.Application.DTOs;

public class SearchProductsQueryDtoValidator : AbstractValidator<SearchProductsQueryDto>
{
    public SearchProductsQueryDtoValidator()
    {
        RuleFor(x => x.Query)
            .NotEmpty().WithMessage("Search query is required.")
            .MaximumLength(200).WithMessage("Search query cannot exceed 200 characters.");
    }
}
