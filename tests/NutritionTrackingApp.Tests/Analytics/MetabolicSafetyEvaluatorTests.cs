using NutritionTrackingApp.Application.Analytics;
using NutritionTrackingApp.Domain.Analytics;

namespace NutritionTrackingApp.Tests.Analytics;

public class MetabolicSafetyEvaluatorTests
{
    private readonly MetabolicSafetyEvaluator _sut = new();

    [Fact]
    public void Evaluate_WhenCaloriesBelow60PercentOfBmr_ReturnsCriticalDeficitWithWarningAndBlocksAdvice()
    {
        var input = new MetabolicSafetyEvaluationInput(
            EvaluatedDailyCalories: 950.0,
            DailyCalorieTarget: 2000.0,
            BmrCalories: 1700.0);

        var result = _sut.Evaluate(input);

        Assert.Equal(MetabolicStatus.CriticalDeficit, result.Status);
        Assert.True(result.BlockWeightLossAdvice);
        Assert.False(string.IsNullOrWhiteSpace(result.WarningMessage));
        Assert.Equal(1020.0, result.CriticalDeficitThresholdCalories);
        Assert.Equal(2300.0, result.CalorieSurplusThresholdCalories);
    }

    [Fact]
    public void Evaluate_WhenCaloriesExactly60PercentOfBmr_ReturnsWithinNorm()
    {
        var input = new MetabolicSafetyEvaluationInput(
            EvaluatedDailyCalories: 1020.0,
            DailyCalorieTarget: 2000.0,
            BmrCalories: 1700.0);

        var result = _sut.Evaluate(input);

        Assert.Equal(MetabolicStatus.WithinNorm, result.Status);
        Assert.False(result.BlockWeightLossAdvice);
        Assert.Null(result.WarningMessage);
    }

    [Fact]
    public void Evaluate_WhenCaloriesExceedDailyTargetByMoreThan15Percent_ReturnsCalorieSurplus()
    {
        var input = new MetabolicSafetyEvaluationInput(
            EvaluatedDailyCalories: 2300.1,
            DailyCalorieTarget: 2000.0,
            BmrCalories: 1700.0);

        var result = _sut.Evaluate(input);

        Assert.Equal(MetabolicStatus.CalorieSurplus, result.Status);
        Assert.False(result.BlockWeightLossAdvice);
        Assert.Null(result.WarningMessage);
    }

    [Fact]
    public void Evaluate_WhenCaloriesExactly15PercentAboveDailyTarget_ReturnsWithinNorm()
    {
        var input = new MetabolicSafetyEvaluationInput(
            EvaluatedDailyCalories: 2300.0,
            DailyCalorieTarget: 2000.0,
            BmrCalories: 1700.0);

        var result = _sut.Evaluate(input);

        Assert.Equal(MetabolicStatus.WithinNorm, result.Status);
        Assert.False(result.BlockWeightLossAdvice);
        Assert.Null(result.WarningMessage);
    }

    [Fact]
    public void Evaluate_WhenProlongedMicronutrientDeficitExists_ReturnsMicronutrientDeficit()
    {
        var micronutrients = new MicronutrientCoverageDto(
            DaysWithMicronutrientData: 3,
            Items:
            [
                new MicronutrientItemCoverageDto("Iron", "mg", 5.0, 18.0, 27.8),
                new MicronutrientItemCoverageDto("VitaminC", "mg", 85.0, 90.0, 94.4)
            ]);
        var input = new MetabolicSafetyEvaluationInput(
            EvaluatedDailyCalories: 1850.0,
            DailyCalorieTarget: 2000.0,
            BmrCalories: 1700.0,
            Micronutrients: micronutrients);

        var result = _sut.Evaluate(input);

        Assert.Equal(MetabolicStatus.MicronutrientDeficit, result.Status);
        Assert.False(result.BlockWeightLossAdvice);
        Assert.False(string.IsNullOrWhiteSpace(result.WarningMessage));
    }

    [Fact]
    public void Evaluate_WhenMicronutrientDeficitIsNotProlonged_ReturnsWithinNorm()
    {
        var micronutrients = new MicronutrientCoverageDto(
            DaysWithMicronutrientData: 2,
            Items:
            [
                new MicronutrientItemCoverageDto("Iron", "mg", 4.0, 18.0, 22.2)
            ]);
        var input = new MetabolicSafetyEvaluationInput(
            EvaluatedDailyCalories: 1850.0,
            DailyCalorieTarget: 2000.0,
            BmrCalories: 1700.0,
            Micronutrients: micronutrients);

        var result = _sut.Evaluate(input);

        Assert.Equal(MetabolicStatus.WithinNorm, result.Status);
        Assert.False(result.BlockWeightLossAdvice);
        Assert.Null(result.WarningMessage);
    }

    [Fact]
    public void Evaluate_WhenBmrIsNullAndIntakeWithinTarget_ReturnsWithinNormWithNullCriticalThreshold()
    {
        var input = new MetabolicSafetyEvaluationInput(
            EvaluatedDailyCalories: 1500.0,
            DailyCalorieTarget: 2000.0,
            BmrCalories: null);

        var result = _sut.Evaluate(input);

        Assert.Equal(MetabolicStatus.WithinNorm, result.Status);
        Assert.Null(result.BmrCalories);
        Assert.Null(result.CriticalDeficitThresholdCalories);
        Assert.False(result.BlockWeightLossAdvice);
    }
}
