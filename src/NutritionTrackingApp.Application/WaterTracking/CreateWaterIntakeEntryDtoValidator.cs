using FluentValidation;
using NutritionTrackingApp.Domain.WaterTracking;

namespace NutritionTrackingApp.Application.WaterTracking;

public class CreateWaterIntakeEntryDtoValidator : AbstractValidator<CreateWaterIntakeEntryDto>
{
    public CreateWaterIntakeEntryDtoValidator()
    {
        RuleFor(x => x.AmountMl)
            .NotNull()
            .When(x => !x.Preset.HasValue)
            .WithMessage("Water amount is required.");

        When(x => x.AmountMl.HasValue, () =>
        {
            RuleFor(x => x.AmountMl!.Value)
                .Cascade(CascadeMode.Stop)
                .GreaterThan(0).WithMessage("Water amount must be greater than 0 ml.")
                .LessThanOrEqualTo(5000).WithMessage("Water amount cannot exceed 5000 ml.")
                .OverridePropertyName(nameof(CreateWaterIntakeEntryDto.AmountMl));
        });

        When(x => x.Preset.HasValue, () =>
        {
            RuleFor(x => x.Preset!.Value)
                .IsInEnum()
                .WithMessage("Preset must be Glass250Ml or Bottle500Ml.")
                .OverridePropertyName(nameof(CreateWaterIntakeEntryDto.Preset));
        });

        RuleFor(x => x.AmountMl)
            .Must((dto, amountMl) => amountMl!.Value == (int)dto.Preset!.Value)
            .When(x =>
                x.AmountMl.HasValue &&
                x.AmountMl.Value >= 1 &&
                x.AmountMl.Value <= 5000 &&
                x.Preset.HasValue &&
                Enum.IsDefined(typeof(WaterPreset), x.Preset.Value))
            .WithMessage("Water amount must match the selected preset.");

        When(x => x.Date.HasValue, () =>
        {
            RuleFor(x => x.Date!.Value)
                .NotEqual(default(DateOnly))
                .WithMessage("Date cannot be empty.")
                .OverridePropertyName(nameof(CreateWaterIntakeEntryDto.Date));
        });

        When(x => x.ConsumedAt.HasValue, () =>
        {
            RuleFor(x => x.ConsumedAt!.Value)
                .NotEqual(default(DateTime))
                .WithMessage("ConsumedAt timestamp cannot be empty.")
                .OverridePropertyName(nameof(CreateWaterIntakeEntryDto.ConsumedAt));
        });
    }
}
