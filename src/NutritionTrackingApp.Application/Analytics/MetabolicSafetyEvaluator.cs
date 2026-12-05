using NutritionTrackingApp.Domain.Analytics;

namespace NutritionTrackingApp.Application.Analytics;

public interface IMetabolicSafetyEvaluator
{
    MetabolicSafetyDto Evaluate(MetabolicSafetyEvaluationInput input);
}

public sealed class MetabolicSafetyEvaluator : IMetabolicSafetyEvaluator
{
    public const double CriticalDeficitBmrRatio = 0.60;
    public const double CalorieSurplusMultiplier = 1.15;
    public const int ProlongedMicronutrientDaysThreshold = 3;
    public const double MicronutrientDeficitPercentThreshold = 50.0;

    private const string CriticalDeficitWarningMessage =
        "Critical caloric deficit detected: daily intake is below 60% of your Basal Metabolic Rate (BMR). Weight-loss recommendations are disabled for your safety.";

    private const string MicronutrientDeficitWarningMessage =
        "Prolonged micronutrient deficit detected in the selected period. Consider diversifying nutrient-dense foods.";

    public MetabolicSafetyDto Evaluate(MetabolicSafetyEvaluationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var evaluatedCalories = Math.Round(input.EvaluatedDailyCalories, 1);
        var bmr = input.BmrCalories is > 0 ? Math.Round(input.BmrCalories.Value, 2) : (double?)null;
        var criticalThreshold = bmr.HasValue ? Math.Round(bmr.Value * CriticalDeficitBmrRatio, 1) : (double?)null;
        var surplusThreshold = Math.Round(Math.Max(0, input.DailyCalorieTarget) * CalorieSurplusMultiplier, 1);

        if (input.BmrCalories is > 0 && input.EvaluatedDailyCalories < input.BmrCalories.Value * CriticalDeficitBmrRatio)
        {
            return new MetabolicSafetyDto(
                MetabolicStatus.CriticalDeficit,
                evaluatedCalories,
                bmr,
                criticalThreshold,
                surplusThreshold,
                BlockWeightLossAdvice: true,
                WarningMessage: CriticalDeficitWarningMessage);
        }

        if (input.DailyCalorieTarget > 0 && input.EvaluatedDailyCalories > input.DailyCalorieTarget * CalorieSurplusMultiplier)
        {
            return new MetabolicSafetyDto(
                MetabolicStatus.CalorieSurplus,
                evaluatedCalories,
                bmr,
                criticalThreshold,
                surplusThreshold,
                BlockWeightLossAdvice: false,
                WarningMessage: null);
        }

        if (input.Micronutrients is { DaysWithMicronutrientData: >= ProlongedMicronutrientDaysThreshold } &&
            input.Micronutrients.Items.Any(i => i.CoveragePercent < MicronutrientDeficitPercentThreshold))
        {
            return new MetabolicSafetyDto(
                MetabolicStatus.MicronutrientDeficit,
                evaluatedCalories,
                bmr,
                criticalThreshold,
                surplusThreshold,
                BlockWeightLossAdvice: false,
                WarningMessage: MicronutrientDeficitWarningMessage);
        }

        return new MetabolicSafetyDto(
            MetabolicStatus.WithinNorm,
            evaluatedCalories,
            bmr,
            criticalThreshold,
            surplusThreshold,
            BlockWeightLossAdvice: false,
            WarningMessage: null);
    }
}
