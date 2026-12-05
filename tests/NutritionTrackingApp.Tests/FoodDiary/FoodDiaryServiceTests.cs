using Moq;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services.FoodDiary;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Tests.FoodDiary;

public class FoodDiaryServiceTests
{
    private static readonly DateOnly TestDate = new(2026, 11, 21);

    private readonly Mock<IFoodDiaryRepository> _diaryRepositoryMock = new();
    private readonly Mock<IProductRepository> _productRepositoryMock = new();
    private readonly FoodDiaryService _sut;

    public FoodDiaryServiceTests()
    {
        _diaryRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<FoodDiaryEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((FoodDiaryEntry e, CancellationToken _) => e);

        _diaryRepositoryMock
            .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<FoodDiaryEntry>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<FoodDiaryEntry> entries, CancellationToken _) => entries.ToList());

        _sut = new FoodDiaryService(
            _diaryRepositoryMock.Object,
            _productRepositoryMock.Object,
            new CreateFoodDiaryEntryDtoValidator());
    }

    [Fact]
    public async Task CreateEntry_With165KcalProductAnd200Grams_Returns330KcalAndPersistsOnce()
    {
        var product = CreateProduct(165, 31, 3.6, 0);
        SetupProduct(product);
        var dto = new CreateFoodDiaryEntryDto(product.Id, TestDate, MealType.Lunch, 200);

        var result = await _sut.CreateEntryAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(330.0, result.Value.Calories);
        Assert.Equal(62.0, result.Value.ProteinGrams);
        Assert.Equal(7.2, result.Value.FatGrams);
        Assert.Equal(0.0, result.Value.CarbsGrams);
        Assert.Equal(product.Name, result.Value.ProductName);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        _diaryRepositoryMock.Verify(
            r => r.AddAsync(
                It.Is<FoodDiaryEntry>(e =>
                    e.ProductId == product.Id &&
                    e.WeightGrams == 200 &&
                    e.Calories == 330.0 &&
                    e.MealType == MealType.Lunch &&
                    e.Date == TestDate),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(52, 0.3, 0.2, 13.8, 120, 62.4, 0.4, 0.2, 16.6)]
    [InlineData(165, 31, 3.6, 0, 30, 49.5, 9.3, 1.1, 0.0)]
    [InlineData(165, 31, 3.6, 0, 100, 165.0, 31.0, 3.6, 0.0)]
    public async Task CreateEntry_ScalesNutrientsProportionallyRoundedToOneDecimal(
        double kcal, double protein, double fat, double carbs,
        double weight,
        double expectedKcal, double expectedProtein, double expectedFat, double expectedCarbs)
    {
        var product = CreateProduct(kcal, protein, fat, carbs);
        SetupProduct(product);
        var dto = new CreateFoodDiaryEntryDto(product.Id, TestDate, MealType.Snack, weight);

        var result = await _sut.CreateEntryAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedKcal, result.Value.Calories);
        Assert.Equal(expectedProtein, result.Value.ProteinGrams);
        Assert.Equal(expectedFat, result.Value.FatGrams);
        Assert.Equal(expectedCarbs, result.Value.CarbsGrams);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public async Task CreateEntry_WithNonPositiveWeight_ReturnsValidationErrorAndDoesNotPersist(double weight)
    {
        var product = CreateProduct(165, 31, 3.6, 0);
        SetupProduct(product);
        var dto = new CreateFoodDiaryEntryDto(product.Id, TestDate, MealType.Lunch, weight);

        var result = await _sut.CreateEntryAsync(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(nameof(CreateFoodDiaryEntryDto.WeightGrams), result.Error.Code);
        _diaryRepositoryMock.Verify(
            r => r.AddAsync(It.IsAny<FoodDiaryEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateEntry_WhenProductNotFound_ReturnsNotFoundAndDoesNotPersist()
    {
        var productId = Guid.NewGuid();
        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product?)null);
        var dto = new CreateFoodDiaryEntryDto(productId, TestDate, MealType.Dinner, 150);

        var result = await _sut.CreateEntryAsync(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("ProductNotFound", result.Error.Code);
        _diaryRepositoryMock.Verify(
            r => r.AddAsync(It.IsAny<FoodDiaryEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteEntry_WhenEntryExists_DeletesOnceAndReturnsSuccess()
    {
        var entry = new FoodDiaryEntry { ProductName = "Chicken Breast", MealType = MealType.Lunch, Date = TestDate };
        _diaryRepositoryMock
            .Setup(r => r.GetByIdAsync(entry.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var result = await _sut.DeleteEntryAsync(entry.Id);

        Assert.True(result.IsSuccess);
        _diaryRepositoryMock.Verify(
            r => r.DeleteAsync(entry, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteEntry_WhenEntryDoesNotExist_ReturnsNotFoundAndDoesNotDelete()
    {
        var id = Guid.NewGuid();
        _diaryRepositoryMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((FoodDiaryEntry?)null);

        var result = await _sut.DeleteEntryAsync(id);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("FoodDiaryEntryNotFound", result.Error.Code);
        _diaryRepositoryMock.Verify(
            r => r.DeleteAsync(It.IsAny<FoodDiaryEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DuplicateMeal_WithNullTargetMealType_CreatesNewEntriesWithDefaultedMealTypeAndPreservedMacros()
    {
        var sourceDate = new DateOnly(2026, 11, 29);
        var targetDate = new DateOnly(2026, 11, 30);
        var sourceEntry1 = new FoodDiaryEntry
        {
            Id = Guid.NewGuid(),
            ProductId = Guid.NewGuid(),
            ProductName = "Chicken Breast",
            Date = sourceDate,
            MealType = MealType.Lunch,
            WeightGrams = 200,
            Calories = 330.0,
            ProteinGrams = 62.0,
            FatGrams = 7.2,
            CarbsGrams = 0.0
        };
        var sourceEntry2 = new FoodDiaryEntry
        {
            Id = Guid.NewGuid(),
            ProductId = Guid.NewGuid(),
            ProductName = "Buckwheat",
            Date = sourceDate,
            MealType = MealType.Lunch,
            WeightGrams = 150,
            Calories = 514.5,
            ProteinGrams = 19.8,
            FatGrams = 5.1,
            CarbsGrams = 107.3
        };
        _diaryRepositoryMock
            .Setup(r => r.GetByDateAndMealTypeAsync(sourceDate, MealType.Lunch, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<FoodDiaryEntry> { sourceEntry1, sourceEntry2 });

        var dto = new DuplicateMealDto(sourceDate, MealType.Lunch, targetDate, null);

        var result = await _sut.DuplicateMealAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);

        var copy1 = result.Value[0];
        Assert.NotEqual(Guid.Empty, copy1.Id);
        Assert.NotEqual(sourceEntry1.Id, copy1.Id);
        Assert.Equal(sourceEntry1.ProductId, copy1.ProductId);
        Assert.Equal(sourceEntry1.ProductName, copy1.ProductName);
        Assert.Equal(targetDate, copy1.Date);
        Assert.Equal(MealType.Lunch, copy1.MealType);
        Assert.Equal(200, copy1.WeightGrams);
        Assert.Equal(330.0, copy1.Calories);
        Assert.Equal(62.0, copy1.ProteinGrams);
        Assert.Equal(7.2, copy1.FatGrams);
        Assert.Equal(0.0, copy1.CarbsGrams);

        var copy2 = result.Value[1];
        Assert.NotEqual(Guid.Empty, copy2.Id);
        Assert.NotEqual(sourceEntry2.Id, copy2.Id);
        Assert.NotEqual(copy1.Id, copy2.Id);
        Assert.Equal(targetDate, copy2.Date);
        Assert.Equal(MealType.Lunch, copy2.MealType);
        Assert.Equal(514.5, copy2.Calories);
        Assert.Equal(19.8, copy2.ProteinGrams);
        Assert.Equal(5.1, copy2.FatGrams);
        Assert.Equal(107.3, copy2.CarbsGrams);

        Assert.Equal(sourceDate, sourceEntry1.Date);
        Assert.Equal(MealType.Lunch, sourceEntry1.MealType);
        Assert.Equal(sourceDate, sourceEntry2.Date);

        _diaryRepositoryMock.Verify(
            r => r.AddRangeAsync(
                It.Is<IEnumerable<FoodDiaryEntry>>(entries => entries.Count() == 2),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DuplicateMeal_WithExplicitTargetMealType_AppliesTargetMealType()
    {
        var sourceDate = new DateOnly(2026, 11, 29);
        var sourceEntry = new FoodDiaryEntry
        {
            Id = Guid.NewGuid(),
            ProductId = Guid.NewGuid(),
            ProductName = "Oatmeal",
            Date = sourceDate,
            MealType = MealType.Breakfast,
            WeightGrams = 80,
            Calories = 311.2,
            ProteinGrams = 13.5,
            FatGrams = 5.5,
            CarbsGrams = 53.0
        };
        _diaryRepositoryMock
            .Setup(r => r.GetByDateAndMealTypeAsync(sourceDate, MealType.Breakfast, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<FoodDiaryEntry> { sourceEntry });

        var dto = new DuplicateMealDto(sourceDate, MealType.Breakfast, sourceDate, MealType.Dinner);

        var result = await _sut.DuplicateMealAsync(dto);

        Assert.True(result.IsSuccess);
        var copy = Assert.Single(result.Value);
        Assert.NotEqual(sourceEntry.Id, copy.Id);
        Assert.Equal(sourceDate, copy.Date);
        Assert.Equal(MealType.Dinner, copy.MealType);
        Assert.Equal(MealType.Breakfast, sourceEntry.MealType);
    }

    [Fact]
    public async Task DuplicateMeal_WhenSourceMealIsEmpty_ReturnsFoodDiaryMealNotFoundAndNeverPersists()
    {
        var sourceDate = new DateOnly(2026, 11, 29);
        var targetDate = new DateOnly(2026, 11, 30);
        _diaryRepositoryMock
            .Setup(r => r.GetByDateAndMealTypeAsync(sourceDate, MealType.Snack, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<FoodDiaryEntry>());

        var dto = new DuplicateMealDto(sourceDate, MealType.Snack, targetDate, null);

        var result = await _sut.DuplicateMealAsync(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("FoodDiaryMealNotFound", result.Error.Code);
        _diaryRepositoryMock.Verify(
            r => r.AddRangeAsync(It.IsAny<IEnumerable<FoodDiaryEntry>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DuplicateMeal_WithSameDateAndNullTargetMealType_ReturnsValidationFailureAndNeverQueriesRepository()
    {
        var date = new DateOnly(2026, 11, 29);
        var dto = new DuplicateMealDto(date, MealType.Lunch, date, null);

        var result = await _sut.DuplicateMealAsync(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        _diaryRepositoryMock.Verify(
            r => r.GetByDateAndMealTypeAsync(It.IsAny<DateOnly>(), It.IsAny<MealType>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _diaryRepositoryMock.Verify(
            r => r.AddRangeAsync(It.IsAny<IEnumerable<FoodDiaryEntry>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DuplicateMeal_WithNullDto_ReturnsValidationFailureAndNeverQueriesRepository()
    {
        var result = await _sut.DuplicateMealAsync(null!);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Body", result.Error.Code);
        _diaryRepositoryMock.Verify(
            r => r.GetByDateAndMealTypeAsync(It.IsAny<DateOnly>(), It.IsAny<MealType>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _diaryRepositoryMock.Verify(
            r => r.AddRangeAsync(It.IsAny<IEnumerable<FoodDiaryEntry>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DuplicateMeal_WhenAuthenticated_ScopesQueryAndCopiedEntriesToCurrentUser()
    {
        var userId = Guid.NewGuid();
        var sourceDate = new DateOnly(2026, 11, 29);
        var targetDate = new DateOnly(2026, 11, 30);
        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.SetupGet(u => u.IsAuthenticated).Returns(true);
        currentUserMock.SetupGet(u => u.UserId).Returns(userId);

        var sourceEntry = new FoodDiaryEntry
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ProductId = Guid.NewGuid(),
            ProductName = "Eggs",
            Date = sourceDate,
            MealType = MealType.Breakfast,
            WeightGrams = 150,
            Calories = 232.5,
            ProteinGrams = 19.5,
            FatGrams = 16.5,
            CarbsGrams = 1.7
        };
        _diaryRepositoryMock
            .Setup(r => r.GetByDateAndMealTypeAsync(sourceDate, MealType.Breakfast, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<FoodDiaryEntry> { sourceEntry });

        var service = new FoodDiaryService(
            _diaryRepositoryMock.Object,
            _productRepositoryMock.Object,
            new CreateFoodDiaryEntryDtoValidator(),
            new DuplicateMealDtoValidator(),
            currentUserMock.Object);

        var result = await service.DuplicateMealAsync(new DuplicateMealDto(sourceDate, MealType.Breakfast, targetDate, null));

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        _diaryRepositoryMock.Verify(
            r => r.GetByDateAndMealTypeAsync(sourceDate, MealType.Breakfast, userId, It.IsAny<CancellationToken>()),
            Times.Once);
        _diaryRepositoryMock.Verify(
            r => r.AddRangeAsync(
                It.Is<IEnumerable<FoodDiaryEntry>>(entries => entries.All(e => e.UserId == userId)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DuplicateMeal_WhenUnauthenticated_ReturnsUnauthorizedAndNeverQueriesRepository()
    {
        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.SetupGet(u => u.IsAuthenticated).Returns(false);
        var service = new FoodDiaryService(
            _diaryRepositoryMock.Object,
            _productRepositoryMock.Object,
            new CreateFoodDiaryEntryDtoValidator(),
            new DuplicateMealDtoValidator(),
            currentUserMock.Object);

        var dto = new DuplicateMealDto(new DateOnly(2026, 11, 29), MealType.Lunch, new DateOnly(2026, 11, 30), null);

        var result = await service.DuplicateMealAsync(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.Equal("Auth.Unauthorized", result.Error.Code);
        _diaryRepositoryMock.Verify(
            r => r.GetByDateAndMealTypeAsync(It.IsAny<DateOnly>(), It.IsAny<MealType>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetEntries_WithSpecificDate_QueriesSingleDateRangeScopedToCurrentUser()
    {
        var userId = Guid.NewGuid();
        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.SetupGet(u => u.IsAuthenticated).Returns(true);
        currentUserMock.SetupGet(u => u.UserId).Returns(userId);

        var storedEntry = new FoodDiaryEntry
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ProductId = Guid.NewGuid(),
            ProductName = "Chicken Breast",
            Date = TestDate,
            MealType = MealType.Lunch,
            WeightGrams = 200,
            Calories = 330.0,
            ProteinGrams = 62.0,
            FatGrams = 7.2,
            CarbsGrams = 0.0
        };
        _diaryRepositoryMock
            .Setup(r => r.GetByDateRangeAsync(TestDate, TestDate, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<FoodDiaryEntry> { storedEntry });

        var service = new FoodDiaryService(
            _diaryRepositoryMock.Object,
            _productRepositoryMock.Object,
            new CreateFoodDiaryEntryDtoValidator(),
            currentUserMock.Object);

        var result = await service.GetEntriesAsync(new GetFoodDiaryEntriesQueryDto(Date: TestDate));

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal(storedEntry.Id, dto.Id);
        Assert.Equal(storedEntry.ProductId, dto.ProductId);
        Assert.Equal("Chicken Breast", dto.ProductName);
        Assert.Equal(TestDate, dto.Date);
        Assert.Equal(MealType.Lunch, dto.MealType);
        Assert.Equal(330.0, dto.Calories);
        _diaryRepositoryMock.Verify(
            r => r.GetByDateRangeAsync(TestDate, TestDate, userId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetEntries_WithDateRange_QueriesInclusiveRangeScopedToCurrentUser()
    {
        var userId = Guid.NewGuid();
        var from = new DateOnly(2026, 11, 20);
        var to = new DateOnly(2026, 11, 25);
        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.SetupGet(u => u.IsAuthenticated).Returns(true);
        currentUserMock.SetupGet(u => u.UserId).Returns(userId);

        var entries = new List<FoodDiaryEntry>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ProductId = Guid.NewGuid(),
                ProductName = "Oatmeal",
                Date = from,
                MealType = MealType.Breakfast,
                WeightGrams = 100,
                Calories = 380.0
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ProductId = Guid.NewGuid(),
                ProductName = "Salmon",
                Date = to,
                MealType = MealType.Dinner,
                WeightGrams = 150,
                Calories = 312.0
            }
        };
        _diaryRepositoryMock
            .Setup(r => r.GetByDateRangeAsync(from, to, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);

        var service = new FoodDiaryService(
            _diaryRepositoryMock.Object,
            _productRepositoryMock.Object,
            new CreateFoodDiaryEntryDtoValidator(),
            currentUserMock.Object);

        var result = await service.GetEntriesAsync(new GetFoodDiaryEntriesQueryDto(From: from, To: to));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Oatmeal", result.Value[0].ProductName);
        Assert.Equal("Salmon", result.Value[1].ProductName);
        _diaryRepositoryMock.Verify(
            r => r.GetByDateRangeAsync(from, to, userId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetEntries_WithNoDateParameters_DefaultsToTodayUtc()
    {
        var userId = Guid.NewGuid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.SetupGet(u => u.IsAuthenticated).Returns(true);
        currentUserMock.SetupGet(u => u.UserId).Returns(userId);

        _diaryRepositoryMock
            .Setup(r => r.GetByDateRangeAsync(today, today, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<FoodDiaryEntry>());

        var service = new FoodDiaryService(
            _diaryRepositoryMock.Object,
            _productRepositoryMock.Object,
            new CreateFoodDiaryEntryDtoValidator(),
            currentUserMock.Object);

        var result = await service.GetEntriesAsync(new GetFoodDiaryEntriesQueryDto());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
        _diaryRepositoryMock.Verify(
            r => r.GetByDateRangeAsync(today, today, userId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetEntries_WhenFromIsGreaterThanTo_ReturnsValidationFailureAndNeverQueriesRepository()
    {
        var userId = Guid.NewGuid();
        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.SetupGet(u => u.IsAuthenticated).Returns(true);
        currentUserMock.SetupGet(u => u.UserId).Returns(userId);

        var service = new FoodDiaryService(
            _diaryRepositoryMock.Object,
            _productRepositoryMock.Object,
            new CreateFoodDiaryEntryDtoValidator(),
            currentUserMock.Object);

        var query = new GetFoodDiaryEntriesQueryDto(
            From: new DateOnly(2026, 11, 25),
            To: new DateOnly(2026, 11, 20));

        var result = await service.GetEntriesAsync(query);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(nameof(GetFoodDiaryEntriesQueryDto.From), result.Error.Code);
        _diaryRepositoryMock.Verify(
            r => r.GetByDateRangeAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetEntries_WhenUnauthenticated_ReturnsUnauthorizedAndNeverQueriesRepository()
    {
        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.SetupGet(u => u.IsAuthenticated).Returns(false);

        var service = new FoodDiaryService(
            _diaryRepositoryMock.Object,
            _productRepositoryMock.Object,
            new CreateFoodDiaryEntryDtoValidator(),
            currentUserMock.Object);

        var result = await service.GetEntriesAsync(new GetFoodDiaryEntriesQueryDto(Date: TestDate));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.Equal("Auth.Unauthorized", result.Error.Code);
        _diaryRepositoryMock.Verify(
            r => r.GetByDateRangeAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private void SetupProduct(Product product)
    {
        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(product.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(product);
    }

    private static Product CreateProduct(double kcal, double protein, double fat, double carbs) => new()
    {
        Name = "Chicken Breast",
        Calories = kcal,
        ProteinGrams = protein,
        FatGrams = fat,
        CarbsGrams = carbs
    };
}
