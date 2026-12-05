using FluentValidation;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Application.Analytics;

public sealed class CreateWeightEntryDtoValidator : AbstractValidator<CreateWeightEntryDto>
{
    public const int MaxNoteLength = 500;

    public CreateWeightEntryDtoValidator()
    {
        RuleFor(x => x.WeightKg)
            .InclusiveBetween(AnthropometryConstants.MinWeightKg, AnthropometryConstants.MaxWeightKg)
            .WithMessage($"Weight must be between {AnthropometryConstants.MinWeightKg} and {AnthropometryConstants.MaxWeightKg} kg.");

        When(x => x.Date.HasValue, () =>
        {
            RuleFor(x => x.Date!.Value)
                .NotEqual(default(DateOnly))
                .WithMessage("Date cannot be empty.")
                .OverridePropertyName(nameof(CreateWeightEntryDto.Date));
        });

        When(x => x.Note is not null, () =>
        {
            RuleFor(x => x.Note!)
                .Must(note => note.Trim().Length <= MaxNoteLength)
                .WithMessage($"Note cannot exceed {MaxNoteLength} characters.")
                .OverridePropertyName(nameof(CreateWeightEntryDto.Note));
        });
    }
}

public sealed class GetWeightDynamicsQueryDtoValidator : AbstractValidator<GetWeightDynamicsQueryDto>
{
    public const int MaxRangeDays = 366;

    public GetWeightDynamicsQueryDtoValidator()
    {
        RuleFor(x => x.StartDate)
            .NotEqual(default(DateOnly))
            .WithMessage("StartDate is required.");

        RuleFor(x => x.EndDate)
            .NotEqual(default(DateOnly))
            .WithMessage("EndDate is required.");

        RuleFor(x => x.StartDate)
            .LessThanOrEqualTo(x => x.EndDate)
            .When(x => x.StartDate != default && x.EndDate != default)
            .WithMessage("StartDate must be less than or equal to EndDate.");

        RuleFor(x => x.EndDate)
            .Must((dto, endDate) => (endDate.DayNumber - dto.StartDate.DayNumber) + 1 <= MaxRangeDays)
            .When(x => x.StartDate != default && x.EndDate != default && x.StartDate <= x.EndDate)
            .WithMessage($"Date range cannot exceed {MaxRangeDays} days.");
    }
}

public sealed class GetDailyReportQueryDtoValidator : AbstractValidator<GetDailyReportQueryDto>
{
    public const int MinDailyWaterGoalMl = 1;
    public const int MaxDailyWaterGoalMl = 20000;

    public GetDailyReportQueryDtoValidator()
    {
        RuleFor(x => x.Date)
            .NotEqual(default(DateOnly))
            .WithMessage("Date is required.");

        RuleFor(x => x.DailyWaterGoalMl)
            .InclusiveBetween(MinDailyWaterGoalMl, MaxDailyWaterGoalMl)
            .WithMessage($"Daily water goal must be between {MinDailyWaterGoalMl} and {MaxDailyWaterGoalMl} ml.");
    }
}

public sealed class GetPeriodReportQueryDtoValidator : AbstractValidator<GetPeriodReportQueryDto>
{
    public const int MaxRangeDays = 366;
    public const int MinDailyWaterGoalMl = 1;
    public const int MaxDailyWaterGoalMl = 20000;

    public GetPeriodReportQueryDtoValidator()
    {
        RuleFor(x => x.StartDate)
            .NotEqual(default(DateOnly))
            .WithMessage("StartDate is required.");

        RuleFor(x => x.EndDate)
            .NotEqual(default(DateOnly))
            .WithMessage("EndDate is required.");

        RuleFor(x => x.StartDate)
            .LessThanOrEqualTo(x => x.EndDate)
            .When(x => x.StartDate != default && x.EndDate != default)
            .WithMessage("StartDate must be less than or equal to EndDate.");

        RuleFor(x => x.EndDate)
            .Must((dto, endDate) => (endDate.DayNumber - dto.StartDate.DayNumber) + 1 <= MaxRangeDays)
            .When(x => x.StartDate != default && x.EndDate != default && x.StartDate <= x.EndDate)
            .WithMessage($"Date range cannot exceed {MaxRangeDays} days.");

        RuleFor(x => x.DailyWaterGoalMl)
            .InclusiveBetween(MinDailyWaterGoalMl, MaxDailyWaterGoalMl)
            .WithMessage($"Daily water goal must be between {MinDailyWaterGoalMl} and {MaxDailyWaterGoalMl} ml.");
    }
}
