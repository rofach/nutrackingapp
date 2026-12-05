using FluentValidation;

namespace NutritionTrackingApp.Application.DTOs;

public class ImportExternalProductDtoValidator : AbstractValidator<ImportExternalProductDto>
{
    public ImportExternalProductDtoValidator()
    {
        RuleFor(x => x.ExternalId)
            .NotEmpty().WithMessage("External product ID is required.")
            .MaximumLength(200).WithMessage("External product ID cannot exceed 200 characters.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Product name is required.")
            .MaximumLength(200).WithMessage("Product name cannot exceed 200 characters.");

        RuleFor(x => x.Calories)
            .GreaterThanOrEqualTo(0).WithMessage("Calories cannot be negative.");

        RuleFor(x => x.ProteinGrams)
            .GreaterThanOrEqualTo(0).WithMessage("Protein cannot be negative.");

        RuleFor(x => x.FatGrams)
            .GreaterThanOrEqualTo(0).WithMessage("Fat cannot be negative.");

        RuleFor(x => x.CarbsGrams)
            .GreaterThanOrEqualTo(0).WithMessage("Carbohydrates cannot be negative.");

        RuleFor(x => x.Brand)
            .MaximumLength(200).When(x => x.Brand is not null)
            .WithMessage("Brand cannot exceed 200 characters.");

        RuleFor(x => x.IngredientsText)
            .MaximumLength(4000).When(x => x.IngredientsText is not null)
            .WithMessage("Ingredients text cannot exceed 4000 characters.");

        RuleFor(x => x.ImageUrl)
            .MaximumLength(1000).When(x => x.ImageUrl is not null)
            .WithMessage("Image URL cannot exceed 1000 characters.");

        When(x => x.Micronutrients is not null, () =>
        {
            RuleFor(x => x.Micronutrients!.VitaminAMcg)
                .GreaterThanOrEqualTo(0).When(x => x.Micronutrients!.VitaminAMcg.HasValue)
                .WithMessage("Vitamin A cannot be negative.");
            RuleFor(x => x.Micronutrients!.VitaminCMg)
                .GreaterThanOrEqualTo(0).When(x => x.Micronutrients!.VitaminCMg.HasValue)
                .WithMessage("Vitamin C cannot be negative.");
            RuleFor(x => x.Micronutrients!.VitaminDMcg)
                .GreaterThanOrEqualTo(0).When(x => x.Micronutrients!.VitaminDMcg.HasValue)
                .WithMessage("Vitamin D cannot be negative.");
            RuleFor(x => x.Micronutrients!.VitaminB12Mcg)
                .GreaterThanOrEqualTo(0).When(x => x.Micronutrients!.VitaminB12Mcg.HasValue)
                .WithMessage("Vitamin B12 cannot be negative.");
            RuleFor(x => x.Micronutrients!.CalciumMg)
                .GreaterThanOrEqualTo(0).When(x => x.Micronutrients!.CalciumMg.HasValue)
                .WithMessage("Calcium cannot be negative.");
            RuleFor(x => x.Micronutrients!.IronMg)
                .GreaterThanOrEqualTo(0).When(x => x.Micronutrients!.IronMg.HasValue)
                .WithMessage("Iron cannot be negative.");
            RuleFor(x => x.Micronutrients!.PotassiumMg)
                .GreaterThanOrEqualTo(0).When(x => x.Micronutrients!.PotassiumMg.HasValue)
                .WithMessage("Potassium cannot be negative.");
            RuleFor(x => x.Micronutrients!.SodiumMg)
                .GreaterThanOrEqualTo(0).When(x => x.Micronutrients!.SodiumMg.HasValue)
                .WithMessage("Sodium cannot be negative.");
        });
    }
}
