using FluentValidation;

namespace NutritionTrackingApp.Application.WaterTracking;

public class GetDailyWaterProgressQueryDtoValidator : AbstractValidator<GetDailyWaterProgressQueryDto>
{
    public GetDailyWaterProgressQueryDtoValidator()
    {
        RuleFor(x => x.Date)
            .NotEqual(default(DateOnly))
            .WithMessage("Date is required.");

        RuleFor(x => x.DailyGoalMl)
            .InclusiveBetween(1, 20000)
            .WithMessage("Daily water goal must be between 1 and 20000 ml.");
    }
}
