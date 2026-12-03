using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services.FoodDiary;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Tests.FoodDiary;

public class UpdateFoodDiaryEntryTests
{
    private static readonly DateOnly TestDate = new(2026, 11, 21);

    private readonly Mock<IFoodDiaryRepository> _diaryRepositoryMock = new();
    private readonly Mock<IProductRepository> _productRepositoryMock = new();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly FoodDiaryService _sut;

    public UpdateFoodDiaryEntryTests()
    {
        _diaryRepositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<FoodDiaryEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((FoodDiaryEntry e, CancellationToken _) => e);

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(u => u.IsAuthenticated).Returns(true);
        currentUser.SetupGet(u => u.UserId).Returns(_userId);

        _sut = new FoodDiaryService(
            _diaryRepositoryMock.Object,
            _productRepositoryMock.Object,
            new CreateFoodDiaryEntryDtoValidator(),
            new DuplicateMealDtoValidator(),
            new UpdateFoodDiaryEntryDtoValidator(),
            currentUser.Object);
    }

    [Fact]
    public async Task UpdateEntry_WithValidData_RecalculatesNutrientsAndPersistsOnce()
    {
        var product = CreateProduct("Chicken Breast", 165, 31, 3.6, 0);
        var entry = CreateEntry(Guid.NewGuid(), _userId);
        SetupEntry(entry);
        SetupProduct(product);
        var dto = new UpdateFoodDiaryEntryDto(product.Id, TestDate, MealType.Dinner, 150);

        var result = await _sut.UpdateEntryAsync(entry.Id, dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(entry.Id, result.Value.Id);
        Assert.Equal(247.5, result.Value.Calories);
        Assert.Equal(46.5, result.Value.ProteinGrams);
        Assert.Equal(5.4, result.Value.FatGrams);
        Assert.Equal(0.0, result.Value.CarbsGrams);
        Assert.Equal(MealType.Dinner, result.Value.MealType);
        Assert.Equal(150, result.Value.WeightGrams);
        _diaryRepositoryMock.Verify(r => r.UpdateAsync(entry, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateEntry_WhenProductReplaced_UsesNewProductData()
    {
        var newProduct = CreateProduct("Apple", 52, 0.3, 0.2, 13.8);
        var entry = CreateEntry(Guid.NewGuid(), _userId);
        SetupEntry(entry);
        SetupProduct(newProduct);
        var dto = new UpdateFoodDiaryEntryDto(newProduct.Id, TestDate, MealType.Snack, 120);

        var result = await _sut.UpdateEntryAsync(entry.Id, dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(newProduct.Id, result.Value.ProductId);
        Assert.Equal("Apple", result.Value.ProductName);
        Assert.Equal(62.4, result.Value.Calories);
        Assert.Equal(16.6, result.Value.CarbsGrams);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(10000.1)]
    public async Task UpdateEntry_WithInvalidWeight_Returns400AndDoesNotPersist(double weight)
    {
        var dto = new UpdateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, MealType.Lunch, weight);

        var result = await _sut.UpdateEntryAsync(Guid.NewGuid(), dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("WeightGrams", result.Error.Code);
        VerifyNotUpdated();
    }

    [Fact]
    public async Task UpdateEntry_WithInvalidMealType_Returns400()
    {
        var dto = new UpdateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, (MealType)99, 100);

        var result = await _sut.UpdateEntryAsync(Guid.NewGuid(), dto);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("MealType", result.Error.Code);
        VerifyNotUpdated();
    }

    [Fact]
    public async Task UpdateEntry_WithEmptyProductId_Returns400()
    {
        var dto = new UpdateFoodDiaryEntryDto(Guid.Empty, TestDate, MealType.Lunch, 100);

        var result = await _sut.UpdateEntryAsync(Guid.NewGuid(), dto);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("ProductId", result.Error.Code);
    }

    [Fact]
    public async Task UpdateEntry_WithDefaultDate_Returns400()
    {
        var dto = new UpdateFoodDiaryEntryDto(Guid.NewGuid(), default, MealType.Lunch, 100);

        var result = await _sut.UpdateEntryAsync(Guid.NewGuid(), dto);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Date", result.Error.Code);
    }

    [Fact]
    public async Task UpdateEntry_WhenEntryNotFound_Returns404AndDoesNotPersist()
    {
        var id = Guid.NewGuid();
        _diaryRepositoryMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((FoodDiaryEntry?)null);
        var dto = new UpdateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, MealType.Lunch, 100);

        var result = await _sut.UpdateEntryAsync(id, dto);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("FoodDiaryEntryNotFound", result.Error.Code);
        VerifyNotUpdated();
    }

    [Fact]
    public async Task UpdateEntry_WhenProductNotFound_Returns404AndDoesNotPersist()
    {
        var entry = CreateEntry(Guid.NewGuid(), _userId);
        SetupEntry(entry);
        var productId = Guid.NewGuid();
        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product?)null);
        var dto = new UpdateFoodDiaryEntryDto(productId, TestDate, MealType.Lunch, 100);

        var result = await _sut.UpdateEntryAsync(entry.Id, dto);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("ProductNotFound", result.Error.Code);
        VerifyNotUpdated();
    }

    [Fact]
    public async Task UpdateEntry_WhenEntryBelongsToAnotherUser_ReturnsForbidden()
    {
        var entry = CreateEntry(Guid.NewGuid(), Guid.NewGuid());
        SetupEntry(entry);
        var dto = new UpdateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, MealType.Lunch, 100);

        var result = await _sut.UpdateEntryAsync(entry.Id, dto);

        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        Assert.Equal("FoodDiary.Forbidden", result.Error.Code);
        VerifyNotUpdated();
    }

    [Fact]
    public async Task Controller_UpdateEntry_Success_Returns200WithEntry()
    {
        var serviceMock = new Mock<IFoodDiaryService>();
        var controller = new FoodDiaryController(serviceMock.Object);
        var id = Guid.NewGuid();
        var request = new UpdateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, MealType.Dinner, 150);
        var response = new FoodDiaryEntryResponseDto(id, request.ProductId, "Chicken Breast", TestDate, MealType.Dinner, 150, 247.5, 46.5, 5.4, 0.0);
        serviceMock
            .Setup(s => s.UpdateEntryAsync(id, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var actionResult = await controller.UpdateEntry(id, request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Equal(response, ok.Value);
    }

    [Fact]
    public async Task Controller_UpdateEntry_ValidationFailure_Returns400()
    {
        var serviceMock = new Mock<IFoodDiaryService>();
        var controller = new FoodDiaryController(serviceMock.Object);
        var request = new UpdateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, MealType.Dinner, 0);
        serviceMock
            .Setup(s => s.UpdateEntryAsync(It.IsAny<Guid>(), request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<FoodDiaryEntryResponseDto>(Error.Validation("WeightGrams", "Weight must be greater than 0.")));

        var actionResult = await controller.UpdateEntry(Guid.NewGuid(), request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(actionResult.Result);
    }

    [Fact]
    public async Task Controller_UpdateEntry_NotFound_Returns404()
    {
        var serviceMock = new Mock<IFoodDiaryService>();
        var controller = new FoodDiaryController(serviceMock.Object);
        var request = new UpdateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, MealType.Dinner, 100);
        serviceMock
            .Setup(s => s.UpdateEntryAsync(It.IsAny<Guid>(), request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<FoodDiaryEntryResponseDto>(Error.NotFound("FoodDiaryEntryNotFound", "not found")));

        var actionResult = await controller.UpdateEntry(Guid.NewGuid(), request, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(actionResult.Result);
    }

    private void VerifyNotUpdated() =>
        _diaryRepositoryMock.Verify(
            r => r.UpdateAsync(It.IsAny<FoodDiaryEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);

    private void SetupEntry(FoodDiaryEntry entry) =>
        _diaryRepositoryMock
            .Setup(r => r.GetByIdAsync(entry.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

    private void SetupProduct(Product product) =>
        _productRepositoryMock
            .Setup(r => r.GetByIdAsync(product.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(product);

    private static FoodDiaryEntry CreateEntry(Guid id, Guid userId) => new()
    {
        Id = id,
        UserId = userId,
        ProductId = Guid.NewGuid(),
        ProductName = "Old product",
        Date = TestDate,
        MealType = MealType.Lunch,
        WeightGrams = 100,
        Calories = 100,
        ProteinGrams = 10,
        FatGrams = 1,
        CarbsGrams = 1
    };

    private static Product CreateProduct(string name, double kcal, double protein, double fat, double carbs) => new()
    {
        Name = name,
        Calories = kcal,
        ProteinGrams = protein,
        FatGrams = fat,
        CarbsGrams = carbs
    };
}
