using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.FoodDiary;

public sealed class DuplicateMealDtoValidatorTests
{
    private static readonly DateOnly SourceDate = new(2026, 11, 29);
    private static readonly DateOnly TargetDate = new(2026, 11, 30);

    private readonly DuplicateMealDtoValidator _sut = new();

    [Fact]
    public void Validate_WithExplicitTargetMealTypeOnDifferentDate_IsValid()
    {
        var dto = new DuplicateMealDto(SourceDate, MealType.Lunch, TargetDate, MealType.Dinner);

        var result = _sut.Validate(dto);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithNullTargetMealTypeOnDifferentDate_IsValid()
    {
        var dto = new DuplicateMealDto(SourceDate, MealType.Breakfast, TargetDate, null);

        var result = _sut.Validate(dto);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithSameDateAndDifferentTargetMealType_IsValid()
    {
        var dto = new DuplicateMealDto(SourceDate, MealType.Breakfast, SourceDate, MealType.Lunch);

        var result = _sut.Validate(dto);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithDefaultSourceDate_FailsOnSourceDate()
    {
        var dto = new DuplicateMealDto(default, MealType.Lunch, TargetDate, MealType.Lunch);

        var result = _sut.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DuplicateMealDto.SourceDate));
    }

    [Fact]
    public void Validate_WithDefaultTargetDate_FailsOnTargetDate()
    {
        var dto = new DuplicateMealDto(SourceDate, MealType.Lunch, default, MealType.Lunch);

        var result = _sut.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DuplicateMealDto.TargetDate));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(99)]
    public void Validate_WithInvalidSourceMealType_FailsOnSourceMealType(int invalidMealType)
    {
        var dto = new DuplicateMealDto(SourceDate, (MealType)invalidMealType, TargetDate, MealType.Lunch);

        var result = _sut.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DuplicateMealDto.SourceMealType));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(99)]
    public void Validate_WithInvalidTargetMealType_FailsOnTargetMealType(int invalidMealType)
    {
        var dto = new DuplicateMealDto(SourceDate, MealType.Lunch, TargetDate, (MealType)invalidMealType);

        var result = _sut.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DuplicateMealDto.TargetMealType));
    }

    [Fact]
    public void Validate_WithSameDateAndSameExplicitTargetMealType_FailsOnTargetDate()
    {
        var dto = new DuplicateMealDto(SourceDate, MealType.Lunch, SourceDate, MealType.Lunch);

        var result = _sut.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DuplicateMealDto.TargetDate));
    }

    [Fact]
    public void Validate_WithSameDateAndNullTargetMealType_FailsOnTargetDate()
    {
        var dto = new DuplicateMealDto(SourceDate, MealType.Lunch, SourceDate, null);

        var result = _sut.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DuplicateMealDto.TargetDate));
    }
}
