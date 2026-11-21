using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.FoodDiary;

public class CreateFoodDiaryEntryDtoValidatorTests
{
    private static readonly DateOnly ValidDate = new(2026, 11, 21);

    private readonly CreateFoodDiaryEntryDtoValidator _sut = new();

    [Theory]
    [InlineData(0.1)]
    [InlineData(100)]
    [InlineData(10000)]
    public void Validate_WithValidWeight_IsValid(double weight)
    {
        var result = _sut.Validate(CreateDto(weight: weight));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(MealType.Breakfast)]
    [InlineData(MealType.Lunch)]
    [InlineData(MealType.Dinner)]
    [InlineData(MealType.Snack)]
    public void Validate_WithEachMealType_IsValid(MealType mealType)
    {
        var result = _sut.Validate(CreateDto(mealType: mealType));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(10000.1)]
    public void Validate_WithInvalidWeight_FailsOnWeightGrams(double weight)
    {
        var result = _sut.Validate(CreateDto(weight: weight));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateFoodDiaryEntryDto.WeightGrams));
    }

    [Fact]
    public void Validate_WithEmptyProductId_FailsOnProductId()
    {
        var result = _sut.Validate(CreateDto(productId: Guid.Empty));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateFoodDiaryEntryDto.ProductId));
    }

    [Fact]
    public void Validate_WithDefaultDate_FailsOnDate()
    {
        var result = _sut.Validate(CreateDto(date: default(DateOnly)));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateFoodDiaryEntryDto.Date));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(99)]
    public void Validate_WithUndefinedMealType_FailsOnMealType(int mealType)
    {
        var result = _sut.Validate(CreateDto(mealType: (MealType)mealType));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateFoodDiaryEntryDto.MealType));
    }

    private static CreateFoodDiaryEntryDto CreateDto(
        Guid? productId = null,
        DateOnly? date = null,
        MealType mealType = MealType.Lunch,
        double weight = 100) =>
        new(productId ?? Guid.NewGuid(), date ?? ValidDate, mealType, weight);
}
