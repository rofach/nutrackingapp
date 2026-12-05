using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services.FoodDiary;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.FoodDiary;

public class FoodDiaryControllerTests
{
    private static readonly DateOnly TestDate = new(2026, 11, 21);

    private readonly Mock<IFoodDiaryService> _serviceMock = new();
    private readonly FoodDiaryController _sut;

    public FoodDiaryControllerTests()
    {
        _sut = new FoodDiaryController(_serviceMock.Object);
    }

    [Fact]
    public async Task GetEntries_WithSpecificDate_Returns200OkWithEntries()
    {
        IReadOnlyList<FoodDiaryEntryResponseDto> expected =
        [
            new FoodDiaryEntryResponseDto(
                Guid.NewGuid(), Guid.NewGuid(), "Chicken Breast", TestDate, MealType.Lunch, 200, 330.0, 62.0, 7.2, 0.0)
        ];
        _serviceMock
            .Setup(s => s.GetEntriesAsync(new GetFoodDiaryEntriesQueryDto(TestDate, null, null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(expected));

        var actionResult = await _sut.GetEntries(date: TestDate, from: null, to: null, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal(expected, okResult.Value);
    }

    [Fact]
    public async Task GetEntries_WithDateRange_Returns200OkWithEntries()
    {
        var from = new DateOnly(2026, 11, 20);
        var to = new DateOnly(2026, 11, 25);
        IReadOnlyList<FoodDiaryEntryResponseDto> expected =
        [
            new FoodDiaryEntryResponseDto(
                Guid.NewGuid(), Guid.NewGuid(), "Oatmeal", from, MealType.Breakfast, 100, 380.0, 13.0, 6.5, 67.0)
        ];
        _serviceMock
            .Setup(s => s.GetEntriesAsync(new GetFoodDiaryEntriesQueryDto(null, from, to), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(expected));

        var actionResult = await _sut.GetEntries(date: null, from: from, to: to, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal(expected, okResult.Value);
    }

    [Fact]
    public async Task GetEntries_WhenFromGreaterThanTo_Returns400BadRequest()
    {
        var from = new DateOnly(2026, 11, 25);
        var to = new DateOnly(2026, 11, 20);
        _serviceMock
            .Setup(s => s.GetEntriesAsync(new GetFoodDiaryEntriesQueryDto(null, from, to), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(
                Error.Validation("From", "From date must be less than or equal to To date.")));

        var actionResult = await _sut.GetEntries(date: null, from: from, to: to, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }

    [Fact]
    public async Task CreateEntry_WithValidData_Returns201CreatedWithEntry()
    {
        var request = new CreateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, MealType.Lunch, 200);
        var created = new FoodDiaryEntryResponseDto(
            Guid.NewGuid(), request.ProductId, "Chicken Breast", TestDate, MealType.Lunch, 200, 330.0, 62.0, 7.2, 0.0);
        _serviceMock
            .Setup(s => s.CreateEntryAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(created));

        var actionResult = await _sut.CreateEntry(request, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status201Created, objectResult.StatusCode);
        Assert.Equal(created, objectResult.Value);
    }

    [Fact]
    public async Task CreateEntry_WithInvalidWeight_Returns400BadRequest()
    {
        var request = new CreateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, MealType.Lunch, 0);
        _serviceMock
            .Setup(s => s.CreateEntryAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<FoodDiaryEntryResponseDto>(
                Error.Validation("WeightGrams", "Weight must be greater than 0.")));

        var actionResult = await _sut.CreateEntry(request, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }

    [Fact]
    public async Task CreateEntry_WhenProductNotFound_Returns404NotFound()
    {
        var request = new CreateFoodDiaryEntryDto(Guid.NewGuid(), TestDate, MealType.Lunch, 100);
        _serviceMock
            .Setup(s => s.CreateEntryAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<FoodDiaryEntryResponseDto>(
                Error.NotFound("ProductNotFound", "Product was not found.")));

        var actionResult = await _sut.CreateEntry(request, CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status404NotFound, notFound.StatusCode);
    }

    [Fact]
    public async Task DeleteEntry_WhenEntryExists_Returns204NoContent()
    {
        var id = Guid.NewGuid();
        _serviceMock
            .Setup(s => s.DeleteEntryAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var actionResult = await _sut.DeleteEntry(id, CancellationToken.None);

        var noContent = Assert.IsType<NoContentResult>(actionResult);
        Assert.Equal(StatusCodes.Status204NoContent, noContent.StatusCode);
    }

    [Fact]
    public async Task DeleteEntry_WhenEntryDoesNotExist_Returns404NotFound()
    {
        var id = Guid.NewGuid();
        _serviceMock
            .Setup(s => s.DeleteEntryAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("FoodDiaryEntryNotFound", "Entry was not found.")));

        var actionResult = await _sut.DeleteEntry(id, CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(actionResult);
        Assert.Equal(StatusCodes.Status404NotFound, notFound.StatusCode);
    }

    [Fact]
    public async Task DuplicateMeal_WhenSuccessful_Returns201CreatedWithDuplicatedEntries()
    {
        var request = new DuplicateMealDto(TestDate, MealType.Lunch, TestDate.AddDays(1), null);
        IReadOnlyList<FoodDiaryEntryResponseDto> duplicated =
        [
            new FoodDiaryEntryResponseDto(
                Guid.NewGuid(), Guid.NewGuid(), "Chicken Breast", TestDate.AddDays(1), MealType.Lunch, 200, 330.0, 62.0, 7.2, 0.0)
        ];
        _serviceMock
            .Setup(s => s.DuplicateMealAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(duplicated));

        var actionResult = await _sut.DuplicateMeal(request, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status201Created, objectResult.StatusCode);
        Assert.Equal(duplicated, objectResult.Value);
    }

    [Fact]
    public async Task DuplicateMeal_WhenSourceMealNotFound_Returns404NotFound()
    {
        var request = new DuplicateMealDto(TestDate, MealType.Dinner, TestDate.AddDays(1), null);
        _serviceMock
            .Setup(s => s.DuplicateMealAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(
                Error.NotFound("FoodDiaryMealNotFound", "No food diary entries were found.")));

        var actionResult = await _sut.DuplicateMeal(request, CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status404NotFound, notFound.StatusCode);
    }

    [Fact]
    public async Task DuplicateMeal_WhenValidationFails_Returns400BadRequest()
    {
        var request = new DuplicateMealDto(TestDate, MealType.Lunch, TestDate, null);
        _serviceMock
            .Setup(s => s.DuplicateMealAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(
                Error.Validation("TargetDate", "Target date and meal type must differ from source date and meal type.")));

        var actionResult = await _sut.DuplicateMeal(request, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }
}
