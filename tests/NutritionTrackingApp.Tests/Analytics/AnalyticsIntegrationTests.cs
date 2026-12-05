using Microsoft.EntityFrameworkCore;
using Moq;
using NutritionTrackingApp.Application.Analytics;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.Analytics;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.Repositories;
using NutritionTrackingApp.Infrastructure.WaterTracking;

namespace NutritionTrackingApp.Tests.Analytics;

public class AnalyticsIntegrationTests : IDisposable
{
    private readonly NutritionDbContext _context;
    private readonly WeightRepository _weightRepository;
    private readonly FoodDiaryRepository _foodDiaryRepository;
    private readonly WaterIntakeRepository _waterIntakeRepository;
    private readonly ProductRepository _productRepository;
    private readonly UserRepository _userRepository;

    public AnalyticsIntegrationTests()
    {
        var options = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new NutritionDbContext(options);
        _weightRepository = new WeightRepository(_context);
        _foodDiaryRepository = new FoodDiaryRepository(_context);
        _waterIntakeRepository = new WaterIntakeRepository(_context);
        _productRepository = new ProductRepository(_context);
        _userRepository = new UserRepository(_context);
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }

    [Fact]
    public async Task DailyReport_Below60PercentBmrReturnsCriticalDeficit_AndRecoversToWithinNormAfterLoggingFood()
    {
        var userId = Guid.NewGuid();
        var date = new DateOnly(2026, 12, 5);
        var user = new User
        {
            Id = userId,
            Email = "safety@example.com",
            NormalizedEmail = "SAFETY@EXAMPLE.COM",
            Profile = new UserProfile
            {
                UserId = userId,
                Gender = Gender.Male,
                Age = 30,
                WeightKg = 80.0,
                HeightCm = 180.0,
                ActivityLevel = ActivityLevel.ModeratelyActive,
                Goal = NutritionGoal.WeightLoss,
                DailyCalorieTarget = 2259.0,
                IsDefaultCalorieTarget = false
            }
        };
        await _userRepository.AddAsync(user);

        var product = await _productRepository.AddAsync(new Product
        {
            Name = "Chicken Rice Bowl",
            Calories = 200.0,
            ProteinGrams = 20.0,
            FatGrams = 5.0,
            CarbsGrams = 20.0
        });

        await _foodDiaryRepository.AddAsync(new FoodDiaryEntry
        {
            UserId = userId,
            ProductId = product.Id,
            ProductName = product.Name,
            Date = date,
            MealType = MealType.Breakfast,
            WeightGrams = 300,
            Calories = 600.0,
            ProteinGrams = 60.0,
            FatGrams = 15.0,
            CarbsGrams = 60.0
        });

        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.Setup(u => u.IsAuthenticated).Returns(true);
        currentUserMock.Setup(u => u.UserId).Returns(userId);

        var analyticsService = new AnalyticsService(
            _foodDiaryRepository,
            _waterIntakeRepository,
            _productRepository,
            _userRepository,
            new NutritionGoalService(new CalculateNutritionGoalDtoValidator()),
            new MetabolicSafetyEvaluator(),
            currentUserMock.Object,
            new GetDailyReportQueryDtoValidator(),
            new GetPeriodReportQueryDtoValidator());

        var deficitResult = await analyticsService.GetDailyReportAsync(new GetDailyReportQueryDto(date));

        Assert.True(deficitResult.IsSuccess);
        Assert.Equal(MetabolicStatus.CriticalDeficit, deficitResult.Value.MetabolicSafety.Status);
        Assert.True(deficitResult.Value.MetabolicSafety.BlockWeightLossAdvice);
        Assert.False(string.IsNullOrWhiteSpace(deficitResult.Value.MetabolicSafety.WarningMessage));

        await _foodDiaryRepository.AddAsync(new FoodDiaryEntry
        {
            UserId = userId,
            ProductId = product.Id,
            ProductName = product.Name,
            Date = date,
            MealType = MealType.Lunch,
            WeightGrams = 550,
            Calories = 1100.0,
            ProteinGrams = 110.0,
            FatGrams = 27.5,
            CarbsGrams = 110.0
        });

        var recoveredResult = await analyticsService.GetDailyReportAsync(new GetDailyReportQueryDto(date));

        Assert.True(recoveredResult.IsSuccess);
        Assert.Equal(1700.0, recoveredResult.Value.Nutrition.ConsumedCalories);
        Assert.Equal(MetabolicStatus.WithinNorm, recoveredResult.Value.MetabolicSafety.Status);
        Assert.False(recoveredResult.Value.MetabolicSafety.BlockWeightLossAdvice);
        Assert.Null(recoveredResult.Value.MetabolicSafety.WarningMessage);
    }

    [Fact]
    public async Task WeightRepository_CrudAndUserIsolation_WorksCorrectly()
    {
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();

        var entryA1 = await _weightRepository.AddAsync(new WeightEntry
        {
            UserId = userA,
            Date = new DateOnly(2026, 12, 1),
            WeightKg = 80.5,
            Note = "Start"
        });
        var entryA2 = await _weightRepository.AddAsync(new WeightEntry
        {
            UserId = userA,
            Date = new DateOnly(2026, 12, 5),
            WeightKg = 79.2,
            Note = "Progress"
        });
        await _weightRepository.AddAsync(new WeightEntry
        {
            UserId = userB,
            Date = new DateOnly(2026, 12, 3),
            WeightKg = 65.0
        });

        var userAEntries = await _weightRepository.GetByDateRangeAsync(
            userA,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 5));

        Assert.Equal(2, userAEntries.Count);
        Assert.All(userAEntries, e => Assert.Equal(userA, e.UserId));
        Assert.Equal(entryA1.Id, userAEntries[0].Id);
        Assert.Equal(entryA2.Id, userAEntries[1].Id);

        var latestA = await _weightRepository.GetLatestAsync(userA);
        Assert.NotNull(latestA);
        Assert.Equal(entryA2.Id, latestA.Id);

        var fetched = await _weightRepository.GetByIdAsync(entryA1.Id);
        Assert.NotNull(fetched);
        await _weightRepository.DeleteAsync(fetched);

        Assert.Null(await _weightRepository.GetByIdAsync(entryA1.Id));
        Assert.Single(await _weightRepository.GetByDateRangeAsync(userB, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5)));
    }

    [Fact]
    public async Task DeleteAccountDataAsync_RemovesUsersWeightEntriesWithoutAffectingOtherUsers()
    {
        var userToDelete = new User
        {
            Email = "delete-me@example.com",
            NormalizedEmail = "DELETE-ME@EXAMPLE.COM",
            Profile = new UserProfile()
        };
        var otherUser = new User
        {
            Email = "keep-me@example.com",
            NormalizedEmail = "KEEP-ME@EXAMPLE.COM",
            Profile = new UserProfile()
        };
        await _userRepository.AddAsync(userToDelete);
        await _userRepository.AddAsync(otherUser);

        await _weightRepository.AddAsync(new WeightEntry
        {
            UserId = userToDelete.Id,
            Date = new DateOnly(2026, 12, 4),
            WeightKg = 78.0
        });
        await _weightRepository.AddAsync(new WeightEntry
        {
            UserId = otherUser.Id,
            Date = new DateOnly(2026, 12, 4),
            WeightKg = 62.0
        });

        await _userRepository.DeleteAccountDataAsync(userToDelete.Id);

        var deletedUserWeights = await _context.WeightEntries
            .Where(w => w.UserId == userToDelete.Id)
            .ToListAsync();
        var remainingUserWeights = await _context.WeightEntries
            .Where(w => w.UserId == otherUser.Id)
            .ToListAsync();

        Assert.Empty(deletedUserWeights);
        Assert.Single(remainingUserWeights);
    }
}
