using FluentValidation;

namespace NutritionTrackingApp.Application.DTOs;

public class GetPagedProductsQueryDtoValidator : AbstractValidator<GetPagedProductsQueryDto>
{
    public GetPagedProductsQueryDtoValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("Page size must be between 1 and 100.");

        RuleFor(x => x.SearchTerm)
            .MaximumLength(200)
            .WithMessage("Search term cannot exceed 200 characters.")
            .When(x => x.SearchTerm is not null);
    }
}
