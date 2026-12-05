using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Analytics;

public record CreateWeightEntryDto(
    double WeightKg,
    DateOnly? Date = null,
    string? Note = null);

public record WeightEntryResponseDto(
    Guid Id,
    DateOnly Date,
    double WeightKg,
    string? Note,
    DateTime CreatedAt);

public record GetWeightDynamicsQueryDto(
    DateOnly StartDate,
    DateOnly EndDate);

public record WeightDynamicsDto(
    DateOnly StartDate,
    DateOnly EndDate,
    IReadOnlyList<WeightEntryResponseDto> Entries,
    int TotalEntries,
    double? StartWeightKg,
    double? LatestWeightKg,
    double? WeightChangeKg,
    double? MinWeightKg,
    double? MaxWeightKg,
    double? AverageWeightKg);

public record GetDailyReportQueryDto(
    DateOnly Date,
    int DailyWaterGoalMl = 2000);

public record GetPeriodReportQueryDto(
    DateOnly StartDate,
    DateOnly EndDate,
    int DailyWaterGoalMl = 2000);

public record NutritionPlanProgressDto(
    double ConsumedCalories,
    double TargetCalories,
    double? CalorieCompletionPercent,
    double ConsumedProteinGrams,
    double? TargetProteinGrams,
    double? ProteinCompletionPercent,
    double ConsumedFatGrams,
    double? TargetFatGrams,
    double? FatCompletionPercent,
    double ConsumedCarbsGrams,
    double? TargetCarbsGrams,
    double? CarbsCompletionPercent);

public record MealCalorieBreakdownDto(
    MealType MealType,
    double Calories,
    double PercentageOfTotal,
    int EntryCount);

public record WaterBalanceSummaryDto(
    int TotalAmountMl,
    int DailyGoalMl,
    double AverageDailyAmountMl,
    double GoalCompletionPercent,
    int DaysGoalMet,
    int TotalDays);

public record MicronutrientItemCoverageDto(
    string Name,
    string Unit,
    double AverageDailyIntake,
    double DailyReferenceIntake,
    double CoveragePercent);

public record MicronutrientCoverageDto(
    int DaysWithMicronutrientData,
    IReadOnlyList<MicronutrientItemCoverageDto> Items);

public record MetabolicSafetyEvaluationInput(
    double EvaluatedDailyCalories,
    double DailyCalorieTarget,
    double? BmrCalories,
    MicronutrientCoverageDto? Micronutrients = null);

public record MetabolicSafetyDto(
    MetabolicStatus Status,
    double EvaluatedDailyCalories,
    double? BmrCalories,
    double? CriticalDeficitThresholdCalories,
    double CalorieSurplusThresholdCalories,
    bool BlockWeightLossAdvice,
    string? WarningMessage);

public record DailyAnalyticsReportDto(
    DateOnly Date,
    NutritionPlanProgressDto Nutrition,
    IReadOnlyList<MealCalorieBreakdownDto> MealBreakdown,
    WaterBalanceSummaryDto Water,
    MicronutrientCoverageDto? Micronutrients,
    MetabolicSafetyDto MetabolicSafety);

public record PeriodAnalyticsReportDto(
    DateOnly StartDate,
    DateOnly EndDate,
    int TotalDays,
    int LoggedFoodDaysCount,
    NutritionPlanProgressDto Nutrition,
    double AverageDailyCalories,
    double AverageDailyProteinGrams,
    double AverageDailyFatGrams,
    double AverageDailyCarbsGrams,
    IReadOnlyList<MealCalorieBreakdownDto> MealBreakdown,
    WaterBalanceSummaryDto Water,
    MicronutrientCoverageDto? Micronutrients,
    MetabolicSafetyDto MetabolicSafety);
