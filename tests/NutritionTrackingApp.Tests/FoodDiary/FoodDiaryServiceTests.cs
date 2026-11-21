using Moq;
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
