using FluentValidation;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;
using NutritionTrackingApp.Domain.WaterTracking;

namespace NutritionTrackingApp.Application.Analytics;

public interface IAnalyticsService
{
    Task<Result<DailyAnalyticsReportDto>> GetDailyReportAsync(
        GetDailyReportQueryDto query,
        CancellationToken cancellationToken = default);
    Task<Result<PeriodAnalyticsReportDto>> GetPeriodReportAsync(
        GetPeriodReportQueryDto query,
        CancellationToken cancellationToken = default);
}

public sealed class AnalyticsService : IAnalyticsService
{
    private static readonly MealType[] OrderedMealTypes =
    [
        MealType.Breakfast,
        MealType.Lunch,
        MealType.Dinner,
        MealType.Snack
    ];

    private static readonly (string Name, string Unit, double DailyReferenceIntake, Func<ProductMicronutrients, double?> Selector)[] MicronutrientDefinitions =
    [
        ("VitaminA", "mcg", 900.0, m => m.VitaminAMcg),
        ("VitaminC", "mg", 90.0, m => m.VitaminCMg),
        ("VitaminD", "mcg", 15.0, m => m.VitaminDMcg),
        ("VitaminB12", "mcg", 2.4, m => m.VitaminB12Mcg),
        ("Calcium", "mg", 1000.0, m => m.CalciumMg),
        ("Iron", "mg", 18.0, m => m.IronMg),
        ("Potassium", "mg", 3400.0, m => m.PotassiumMg),
        ("Sodium", "mg", 2300.0, m => m.SodiumMg)
    ];

    private readonly IFoodDiaryRepository _foodDiaryRepository;
    private readonly IWaterIntakeRepository _waterIntakeRepository;
    private readonly IProductRepository _productRepository;
    private readonly IUserRepository _userRepository;
    private readonly INutritionGoalService _nutritionGoalService;
    private readonly IMetabolicSafetyEvaluator _metabolicSafetyEvaluator;
    private readonly ICurrentUserService _currentUserService;
    private readonly IValidator<GetDailyReportQueryDto> _dailyValidator;
    private readonly IValidator<GetPeriodReportQueryDto> _periodValidator;

    public AnalyticsService(
        IFoodDiaryRepository foodDiaryRepository,
        IWaterIntakeRepository waterIntakeRepository,
        IProductRepository productRepository,
        IUserRepository userRepository,
        INutritionGoalService nutritionGoalService,
        IMetabolicSafetyEvaluator metabolicSafetyEvaluator,
        ICurrentUserService currentUserService,
        IValidator<GetDailyReportQueryDto> dailyValidator,
        IValidator<GetPeriodReportQueryDto> periodValidator)
    {
        _foodDiaryRepository = foodDiaryRepository;
        _waterIntakeRepository = waterIntakeRepository;
        _productRepository = productRepository;
        _userRepository = userRepository;
        _nutritionGoalService = nutritionGoalService;
        _metabolicSafetyEvaluator = metabolicSafetyEvaluator;
        _currentUserService = currentUserService;
        _dailyValidator = dailyValidator;
        _periodValidator = periodValidator;
    }

    public async Task<Result<DailyAnalyticsReportDto>> GetDailyReportAsync(
        GetDailyReportQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Result.Failure<DailyAnalyticsReportDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (query is null)
            return Result.Failure<DailyAnalyticsReportDto>(Error.Validation("Query", "Query parameters cannot be null."));

        var validationResult = await _dailyValidator.ValidateAsync(query, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<DailyAnalyticsReportDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Result.Failure<DailyAnalyticsReportDto>(Error.NotFound("User.NotFound", "User profile was not found."));

        var targets = await ResolveNutritionTargetsAsync(user.Profile, cancellationToken);
        var foodEntries = await _foodDiaryRepository.GetByDateRangeAsync(query.Date, query.Date, userId, cancellationToken);
        var waterEntries = await _waterIntakeRepository.GetByDateRangeAsync(query.Date, query.Date, userId, cancellationToken);

        var totalCalories = foodEntries.Sum(e => e.Calories);
        var totalProtein = foodEntries.Sum(e => e.ProteinGrams);
        var totalFat = foodEntries.Sum(e => e.FatGrams);
        var totalCarbs = foodEntries.Sum(e => e.CarbsGrams);

        var nutrition = BuildNutritionProgress(
            totalCalories,
            totalProtein,
            totalFat,
            totalCarbs,
            targets.DailyCalories,
            targets.ProteinGrams,
            targets.FatGrams,
            targets.CarbsGrams);

        var mealBreakdown = BuildMealBreakdown(foodEntries, totalCalories);
        var water = BuildWaterSummary(waterEntries, query.DailyWaterGoalMl, totalDays: 1);
        var micronutrients = await BuildMicronutrientCoverageAsync(foodEntries, cancellationToken);

        var metabolicSafety = _metabolicSafetyEvaluator.Evaluate(new MetabolicSafetyEvaluationInput(
            totalCalories,
            targets.DailyCalories,
            targets.BmrCalories,
            micronutrients));

        return Result.Success(new DailyAnalyticsReportDto(
            query.Date,
            nutrition,
            mealBreakdown,
            water,
            micronutrients,
            metabolicSafety));
    }

    public async Task<Result<PeriodAnalyticsReportDto>> GetPeriodReportAsync(
        GetPeriodReportQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Result.Failure<PeriodAnalyticsReportDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (query is null)
            return Result.Failure<PeriodAnalyticsReportDto>(Error.Validation("Query", "Query parameters cannot be null."));

        var validationResult = await _periodValidator.ValidateAsync(query, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<PeriodAnalyticsReportDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Result.Failure<PeriodAnalyticsReportDto>(Error.NotFound("User.NotFound", "User profile was not found."));

        var totalDays = (query.EndDate.DayNumber - query.StartDate.DayNumber) + 1;
        var targets = await ResolveNutritionTargetsAsync(user.Profile, cancellationToken);
        var foodEntries = await _foodDiaryRepository.GetByDateRangeAsync(query.StartDate, query.EndDate, userId, cancellationToken);
        var waterEntries = await _waterIntakeRepository.GetByDateRangeAsync(query.StartDate, query.EndDate, userId, cancellationToken);

        var totalCalories = foodEntries.Sum(e => e.Calories);
        var totalProtein = foodEntries.Sum(e => e.ProteinGrams);
        var totalFat = foodEntries.Sum(e => e.FatGrams);
        var totalCarbs = foodEntries.Sum(e => e.CarbsGrams);

        var loggedFoodDaysCount = foodEntries.Select(e => e.Date).Distinct().Count();
        var evaluatedDailyCalories = loggedFoodDaysCount > 0 ? totalCalories / loggedFoodDaysCount : 0.0;
        var avgDailyProtein = loggedFoodDaysCount > 0 ? Math.Round(totalProtein / loggedFoodDaysCount, 1) : 0.0;
        var avgDailyFat = loggedFoodDaysCount > 0 ? Math.Round(totalFat / loggedFoodDaysCount, 1) : 0.0;
        var avgDailyCarbs = loggedFoodDaysCount > 0 ? Math.Round(totalCarbs / loggedFoodDaysCount, 1) : 0.0;

        var nutrition = BuildNutritionProgress(
            totalCalories,
            totalProtein,
            totalFat,
            totalCarbs,
            targets.DailyCalories * totalDays,
            targets.ProteinGrams.HasValue ? targets.ProteinGrams.Value * totalDays : null,
            targets.FatGrams.HasValue ? targets.FatGrams.Value * totalDays : null,
            targets.CarbsGrams.HasValue ? targets.CarbsGrams.Value * totalDays : null);

        var mealBreakdown = BuildMealBreakdown(foodEntries, totalCalories);
        var water = BuildWaterSummary(waterEntries, query.DailyWaterGoalMl, totalDays);
        var micronutrients = await BuildMicronutrientCoverageAsync(foodEntries, cancellationToken);

        var metabolicSafety = _metabolicSafetyEvaluator.Evaluate(new MetabolicSafetyEvaluationInput(
            evaluatedDailyCalories,
            targets.DailyCalories,
            targets.BmrCalories,
            micronutrients));

        return Result.Success(new PeriodAnalyticsReportDto(
            query.StartDate,
            query.EndDate,
            totalDays,
            loggedFoodDaysCount,
            nutrition,
            Math.Round(evaluatedDailyCalories, 1),
            avgDailyProtein,
            avgDailyFat,
            avgDailyCarbs,
            mealBreakdown,
            water,
            micronutrients,
            metabolicSafety));
    }

    private async Task<ResolvedNutritionTargets> ResolveNutritionTargetsAsync(
        UserProfile? profile,
        CancellationToken cancellationToken)
    {
        if (profile is null)
        {
            return new ResolvedNutritionTargets(
                UserProfile.DefaultDailyCalorieTarget,
                null,
                null,
                null,
                null);
        }

        if (HasCompleteAnthropometry(profile))
        {
            var calcResult = await _nutritionGoalService.CalculateGoalsAsync(
                new CalculateNutritionGoalDto(
                    profile.Gender!.Value,
                    profile.Age!.Value,
                    profile.WeightKg!.Value,
                    profile.HeightCm!.Value,
                    profile.ActivityLevel!.Value,
                    profile.Goal!.Value),
                cancellationToken);

            if (calcResult.IsSuccess)
            {
                return new ResolvedNutritionTargets(
                    profile.DailyCalorieTarget > 0 ? profile.DailyCalorieTarget : calcResult.Value.TargetCalories,
                    profile.ProteinGrams ?? calcResult.Value.ProteinGrams,
                    profile.FatGrams ?? calcResult.Value.FatGrams,
                    profile.CarbsGrams ?? calcResult.Value.CarbsGrams,
                    calcResult.Value.Bmr);
            }
        }

        return new ResolvedNutritionTargets(
            profile.DailyCalorieTarget > 0 ? profile.DailyCalorieTarget : UserProfile.DefaultDailyCalorieTarget,
            profile.ProteinGrams,
            profile.FatGrams,
            profile.CarbsGrams,
            null);
    }

    private static bool HasCompleteAnthropometry(UserProfile p) =>
        p.Age.HasValue &&
        p.Gender.HasValue &&
        p.HeightCm.HasValue &&
        p.WeightKg.HasValue &&
        p.ActivityLevel.HasValue &&
        p.Goal.HasValue;

    private static NutritionPlanProgressDto BuildNutritionProgress(
        double consumedCalories,
        double consumedProtein,
        double consumedFat,
        double consumedCarbs,
        double targetCalories,
        double? targetProtein,
        double? targetFat,
        double? targetCarbs)
    {
        return new NutritionPlanProgressDto(
            Math.Round(consumedCalories, 1),
            Math.Round(targetCalories, 1),
            ComputePercent(consumedCalories, targetCalories),
            Math.Round(consumedProtein, 1),
            targetProtein.HasValue ? Math.Round(targetProtein.Value, 1) : null,
            ComputePercent(consumedProtein, targetProtein),
            Math.Round(consumedFat, 1),
            targetFat.HasValue ? Math.Round(targetFat.Value, 1) : null,
            ComputePercent(consumedFat, targetFat),
            Math.Round(consumedCarbs, 1),
            targetCarbs.HasValue ? Math.Round(targetCarbs.Value, 1) : null,
            ComputePercent(consumedCarbs, targetCarbs));
    }

    private static double? ComputePercent(double consumed, double? target)
    {
        if (!target.HasValue || target.Value <= 0)
            return null;

        return Math.Round(consumed / target.Value * 100.0, 1);
    }

    private static IReadOnlyList<MealCalorieBreakdownDto> BuildMealBreakdown(
        IReadOnlyList<FoodDiaryEntry> entries,
        double totalCalories)
    {
        var grouped = entries
            .GroupBy(e => e.MealType)
            .ToDictionary(g => g.Key, g => (Calories: g.Sum(e => e.Calories), Count: g.Count()));

        var result = new List<MealCalorieBreakdownDto>(OrderedMealTypes.Length);
        foreach (var mealType in OrderedMealTypes)
        {
            var (calories, count) = grouped.TryGetValue(mealType, out var stats) ? stats : (0.0, 0);
            var percentage = totalCalories > 0 ? Math.Round(calories / totalCalories * 100.0, 1) : 0.0;
            result.Add(new MealCalorieBreakdownDto(
                mealType,
                Math.Round(calories, 1),
                percentage,
                count));
        }

        return result;
    }

    private static WaterBalanceSummaryDto BuildWaterSummary(
        IReadOnlyList<WaterIntakeEntry> entries,
        int dailyGoalMl,
        int totalDays)
    {
        var totalAmountMl = entries.Sum(e => e.AmountMl);
        var averageDaily = Math.Round((double)totalAmountMl / totalDays, 1);
        var goalCompletion = Math.Round((double)totalAmountMl / (dailyGoalMl * (double)totalDays) * 100.0, 1);
        var daysGoalMet = entries
            .GroupBy(e => e.Date)
            .Count(g => g.Sum(e => e.AmountMl) >= dailyGoalMl);

        return new WaterBalanceSummaryDto(
            totalAmountMl,
            dailyGoalMl,
            averageDaily,
            goalCompletion,
            daysGoalMet,
            totalDays);
    }

    private async Task<MicronutrientCoverageDto?> BuildMicronutrientCoverageAsync(
        IReadOnlyList<FoodDiaryEntry> foodEntries,
        CancellationToken cancellationToken)
    {
        if (foodEntries.Count == 0)
            return null;

        var productsById = new Dictionary<Guid, Product>();
        foreach (var productId in foodEntries.Select(e => e.ProductId).Distinct())
        {
            var product = await _productRepository.GetByIdAsync(productId, cancellationToken);
            if (product is not null)
                productsById[productId] = product;
        }

        var totals = new double[MicronutrientDefinitions.Length];
        var hasData = new bool[MicronutrientDefinitions.Length];
        var daysWithMicronutrientData = new HashSet<DateOnly>();

        foreach (var entry in foodEntries)
        {
            if (!productsById.TryGetValue(entry.ProductId, out var product) || product.Micronutrients is null)
                continue;

            var factor = entry.WeightGrams / 100.0;
            var entryHasAnyMicronutrient = false;

            for (var i = 0; i < MicronutrientDefinitions.Length; i++)
            {
                var valuePer100g = MicronutrientDefinitions[i].Selector(product.Micronutrients);
                if (valuePer100g.HasValue)
                {
                    totals[i] += valuePer100g.Value * factor;
                    hasData[i] = true;
                    entryHasAnyMicronutrient = true;
                }
            }

            if (entryHasAnyMicronutrient)
                daysWithMicronutrientData.Add(entry.Date);
        }

        if (daysWithMicronutrientData.Count == 0)
            return null;

        var items = new List<MicronutrientItemCoverageDto>();
        for (var i = 0; i < MicronutrientDefinitions.Length; i++)
        {
            if (!hasData[i])
                continue;

            var def = MicronutrientDefinitions[i];
            var avgDailyIntake = totals[i] / daysWithMicronutrientData.Count;
            var coveragePercent = Math.Round(avgDailyIntake / def.DailyReferenceIntake * 100.0, 1);

            items.Add(new MicronutrientItemCoverageDto(
                def.Name,
                def.Unit,
                Math.Round(avgDailyIntake, 2),
                def.DailyReferenceIntake,
                coveragePercent));
        }

        return items.Count > 0
            ? new MicronutrientCoverageDto(daysWithMicronutrientData.Count, items)
            : null;
    }

    private bool TryGetAuthenticatedUserId(out Guid userId)
    {
        if (_currentUserService.IsAuthenticated &&
            _currentUserService.UserId.HasValue &&
            _currentUserService.UserId.Value != Guid.Empty)
        {
            userId = _currentUserService.UserId.Value;
            return true;
        }

        userId = Guid.Empty;
        return false;
    }

    private sealed record ResolvedNutritionTargets(
        double DailyCalories,
        double? ProteinGrams,
        double? FatGrams,
        double? CarbsGrams,
        double? BmrCalories);
}
