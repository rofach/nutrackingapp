using FluentValidation;

namespace NutritionTrackingApp.Application.DTOs;

public sealed class GetFoodDiaryEntriesQueryDtoValidator : AbstractValidator<GetFoodDiaryEntriesQueryDto>
{
    public GetFoodDiaryEntriesQueryDtoValidator()
    {
        When(x => x.Date.HasValue, () =>
        {
            RuleFor(x => x.Date!.Value)
                .NotEqual(default(DateOnly))
                .WithMessage("Date cannot be empty.")
                .OverridePropertyName(nameof(GetFoodDiaryEntriesQueryDto.Date));
        });

        When(x => x.From.HasValue, () =>
        {
            RuleFor(x => x.From!.Value)
                .NotEqual(default(DateOnly))
                .WithMessage("From date cannot be empty.")
                .OverridePropertyName(nameof(GetFoodDiaryEntriesQueryDto.From));
        });

        When(x => x.To.HasValue, () =>
        {
            RuleFor(x => x.To!.Value)
                .NotEqual(default(DateOnly))
                .WithMessage("To date cannot be empty.")
                .OverridePropertyName(nameof(GetFoodDiaryEntriesQueryDto.To));
        });

        RuleFor(x => x.Date)
            .Must((dto, _) => !dto.From.HasValue && !dto.To.HasValue)
            .When(x => x.Date.HasValue)
            .WithMessage("Specify either 'date' or 'from'/'to' date range, not both.");

        RuleFor(x => x.From)
            .Must((dto, from) => from!.Value <= dto.To!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("From date must be less than or equal to To date.");
    }
}
