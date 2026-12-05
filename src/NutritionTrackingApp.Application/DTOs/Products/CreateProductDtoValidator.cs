using FluentValidation;

namespace NutritionTrackingApp.Application.DTOs;

public class CreateProductDtoValidator : AbstractValidator<CreateProductDto>
{
    public CreateProductDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Product name is required.")
            .MaximumLength(200).WithMessage("Product name cannot exceed 200 characters.");

        RuleFor(x => x.Category)
            .MaximumLength(100).WithMessage("Category cannot exceed 100 characters.")
            .When(x => x.Category is not null);

        RuleFor(x => x.Calories)
            .GreaterThanOrEqualTo(0).WithMessage("Calories cannot be negative.");

        RuleFor(x => x.ProteinGrams)
            .GreaterThanOrEqualTo(0).WithMessage("Protein cannot be negative.");

        RuleFor(x => x.FatGrams)
            .GreaterThanOrEqualTo(0).WithMessage("Fat cannot be negative.");

        RuleFor(x => x.CarbsGrams)
            .GreaterThanOrEqualTo(0).WithMessage("Carbohydrates cannot be negative.");
    }
}

