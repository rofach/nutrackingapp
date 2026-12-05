using Moq;
using NutritionTrackingApp.Application.Analytics;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;
using NutritionTrackingApp.Domain.WaterTracking;

namespace NutritionTrackingApp.Tests.Analytics;

public class AnalyticsServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateOnly TestDate = new(2026, 12, 5);

    private readonly Mock<IFoodDiaryRepository> _foodDiaryRepositoryMock = new();
    private readonly Mock<IWaterIntakeRepository> _waterIntakeRepositoryMock = new();
    private readonly Mock<IProductRepository> _productRepositoryMock = new();
    private readonly Mock<IUserRepository> _userRepositoryMock = new();
    private readonly Mock<ICurrentUserService> _currentUserMock = new();
    private readonly AnalyticsService _sut;

    public AnalyticsServiceTests()
    {
        _currentUserMock.Setup(u => u.IsAuthenticated).Returns(true);
        _currentUserMock.Setup(u => u.UserId).Returns(UserId);

        var nutritionGoalService = new NutritionGoalService(new CalculateNutritionGoalDtoValidator());
        var evaluator = new MetabolicSafetyEvaluator();

        _sut = new AnalyticsService(
            _foodDiaryRepositoryMock.Object,
            _waterIntakeRepositoryMock.Object,
            _productRepositoryMock.Object,
            _userRepositoryMock.Object,
            nutritionGoalService,
            evaluator,
            _currentUserMock.Object,
            new GetDailyReportQueryDtoValidator(),
            new GetPeriodReportQueryDtoValidator());
    }

    [Fact]
    public async Task GetDailyReportAsync_AggregatesMacrosMealBreakdownWaterAndMetabolicStatus()
    {
        var user = CreateUserWithCompleteProfile();
        var productId = Guid.NewGuid();
        _userRepositoryMock.Setup(r => r.GetByIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _foodDiaryRepositoryMock
            .Setup(r => r.GetByDateRangeAsync(TestDate, TestDate, UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new FoodDiaryEntry
                {
                    UserId = UserId,
                    ProductId = productId,
                    ProductName = "Oats",
                    Date = TestDate,
                    MealType = MealType.Breakfast,
                    WeightGrams = 100,
                    Calories = 500,
                    ProteinGrams = 20,
                    FatGrams = 10,
                    CarbsGrams = 80
                },
                new FoodDiaryEntry
                {
                    UserId = UserId,
                    ProductId = productId,
                    ProductName = "Chicken Bowl",
                    Date = TestDate,
                    MealType = MealType.Lunch,
                    WeightGrams = 300,
                    Calories = 1300,
                    ProteinGrams = 110,
                    FatGrams = 40,
                    CarbsGrams = 120
                }
            ]);
        _waterIntakeRepositoryMock
            .Setup(r => r.GetByDateRangeAsync(TestDate, TestDate, UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new WaterIntakeEntry { UserId = UserId, Date = TestDate, AmountMl = 500, ConsumedAt = DateTime.UtcNow },
                new WaterIntakeEntry { UserId = UserId, Date = TestDate, AmountMl = 1500, ConsumedAt = DateTime.UtcNow }
            ]);
        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Product { Id = productId, Name = "Oats" });

        var result = await _sut.GetDailyReportAsync(new GetDailyReportQueryDto(TestDate, 2000));

        Assert.True(result.IsSuccess);
        var report = result.Value;
        Assert.Equal(1800.0, report.Nutrition.ConsumedCalories);
        Assert.Equal(2200.0, report.Nutrition.TargetCalories);
        Assert.Equal(81.8, report.Nutrition.CalorieCompletionPercent);
        Assert.Equal(130.0, report.Nutrition.ConsumedProteinGrams);
        Assert.Equal(4, report.MealBreakdown.Count);
        Assert.Equal(500.0, report.MealBreakdown.Single(m => m.MealType == MealType.Breakfast).Calories);
        Assert.Equal(1300.0, report.MealBreakdown.Single(m => m.MealType == MealType.Lunch).Calories);
        Assert.Equal(0.0, report.MealBreakdown.Single(m => m.MealType == MealType.Dinner).Calories);
        Assert.Equal(2000, report.Water.TotalAmountMl);
        Assert.Equal(100.0, report.Water.GoalCompletionPercent);
        Assert.Equal(1, report.Water.DaysGoalMet);
        Assert.Equal(MetabolicStatus.WithinNorm, report.MetabolicSafety.Status);
        Assert.False(report.MetabolicSafety.BlockWeightLossAdvice);
    }

    [Fact]
    public async Task GetPeriodReportAsync_AggregatesPeriodStatsWaterAndMetabolicStatus()
    {
        var start = new DateOnly(2026, 12, 1);
        var end = new DateOnly(2026, 12, 3);
        var user = CreateUserWithCompleteProfile();
        var productId = Guid.NewGuid();
        _userRepositoryMock.Setup(r => r.GetByIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _foodDiaryRepositoryMock
            .Setup(r => r.GetByDateRangeAsync(start, end, UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new FoodDiaryEntry { UserId = UserId, ProductId = productId, Date = new DateOnly(2026, 12, 1), MealType = MealType.Lunch, WeightGrams = 200, Calories = 2600, ProteinGrams = 150, FatGrams = 80, CarbsGrams = 300 },
                new FoodDiaryEntry { UserId = UserId, ProductId = productId, Date = new DateOnly(2026, 12, 2), MealType = MealType.Dinner, WeightGrams = 200, Calories = 2800, ProteinGrams = 160, FatGrams = 90, CarbsGrams = 320 }
            ]);
        _waterIntakeRepositoryMock
            .Setup(r => r.GetByDateRangeAsync(start, end, UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new WaterIntakeEntry { UserId = UserId, Date = new DateOnly(2026, 12, 1), AmountMl = 2200, ConsumedAt = DateTime.UtcNow },
                new WaterIntakeEntry { UserId = UserId, Date = new DateOnly(2026, 12, 2), AmountMl = 1500, ConsumedAt = DateTime.UtcNow },
                new WaterIntakeEntry { UserId = UserId, Date = new DateOnly(2026, 12, 3), AmountMl = 2000, ConsumedAt = DateTime.UtcNow }
            ]);
        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Product { Id = productId, Name = "Meal" });

        var result = await _sut.GetPeriodReportAsync(new GetPeriodReportQueryDto(start, end, 2000));

        Assert.True(result.IsSuccess);
        var report = result.Value;
        Assert.Equal(3, report.TotalDays);
        Assert.Equal(2, report.LoggedFoodDaysCount);
        Assert.Equal(5400.0, report.Nutrition.ConsumedCalories);
        Assert.Equal(2700.0, report.AverageDailyCalories);
        Assert.Equal(5700, report.Water.TotalAmountMl);
        Assert.Equal(2, report.Water.DaysGoalMet);
        Assert.Equal(MetabolicStatus.CalorieSurplus, report.MetabolicSafety.Status);
    }

    [Fact]
    public async Task GetPeriodReportAsync_WhenStartDateGreaterThanEndDate_ReturnsValidationFailure()
    {
        var result = await _sut.GetPeriodReportAsync(
            new GetPeriodReportQueryDto(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 1)));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    private static User CreateUserWithCompleteProfile() => new()
    {
        Id = UserId,
        Email = "user@example.com",
        NormalizedEmail = "USER@EXAMPLE.COM",
        Profile = new UserProfile
        {
            UserId = UserId,
            Gender = Gender.Male,
            Age = 30,
            WeightKg = 80.0,
            HeightCm = 180.0,
            ActivityLevel = ActivityLevel.ModeratelyActive,
            Goal = NutritionGoal.WeightLoss,
            DailyCalorieTarget = 2200.0,
            ProteinGrams = 160.0,
            FatGrams = 61.1,
            CarbsGrams = 252.5,
            IsDefaultCalorieTarget = false
        }
    };
}
