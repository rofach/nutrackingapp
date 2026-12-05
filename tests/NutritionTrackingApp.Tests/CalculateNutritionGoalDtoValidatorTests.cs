using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Domain.Enums;
using Xunit;

namespace NutritionTrackingApp.Tests;

public class CalculateNutritionGoalDtoValidatorTests
{
    private readonly CalculateNutritionGoalDtoValidator _validator = new();

    [Fact]
    public void Validate_WithValidDto_ReturnsValidResult()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 25,
            WeightKg: 80.0,
            HeightCm: 180.0,
            ActivityLevel: ActivityLevel.ModeratelyActive,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(120)]
    public void Validate_BoundaryAge_ReturnsValidResult(int validAge)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: validAge,
            WeightKg: 70.0,
            HeightCm: 170.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(50.0)]
    [InlineData(260.0)]
    public void Validate_BoundaryHeight_ReturnsValidResult(double validHeight)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Female,
            Age: 30,
            WeightKg: 55.0,
            HeightCm: validHeight,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(20.0)]
    [InlineData(400.0)]
    public void Validate_BoundaryWeight_ReturnsValidResult(double validWeight)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 30,
            WeightKg: validWeight,
            HeightCm: 180.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(5)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(121)]
    [InlineData(150)]
    public void Validate_InvalidAge_HasInvalidAgeError(int invalidAge)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: invalidAge,
            WeightKg: 70.0,
            HeightCm: 170.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorCode == "InvalidAge" && e.ErrorMessage == "Age must be between 10 and 120.");
    }

    [Theory]
    [InlineData(19.9)]
    [InlineData(10.0)]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(-50.0)]
    public void Validate_InvalidWeight_HasInvalidWeightError(double invalidWeight)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 25,
            WeightKg: invalidWeight,
            HeightCm: 170.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorCode == "InvalidWeight" && e.ErrorMessage == "Weight must be at least 20 kg.");
    }

    [Theory]
    [InlineData(400.1)]
    [InlineData(500.0)]
    public void Validate_WeightAboveUpperBound_HasInvalidWeightError(double invalidWeight)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 25,
            WeightKg: invalidWeight,
            HeightCm: 170.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorCode == "InvalidWeight" && e.ErrorMessage == "Weight must be at most 400 kg.");
    }

    [Theory]
    [InlineData(49.9)]
    [InlineData(30.0)]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    public void Validate_InvalidHeight_HasInvalidHeightError(double invalidHeight)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 25,
            WeightKg: 70.0,
            HeightCm: invalidHeight,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorCode == "InvalidHeight" && e.ErrorMessage == "Height must be at least 50 cm.");
    }

    [Theory]
    [InlineData(260.1)]
    [InlineData(300.0)]
    public void Validate_HeightAboveUpperBound_HasInvalidHeightError(double invalidHeight)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 25,
            WeightKg: 70.0,
            HeightCm: invalidHeight,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorCode == "InvalidHeight" && e.ErrorMessage == "Height must be at most 260 cm.");
    }

    [Fact]
    public void Validate_InvalidGender_HasInvalidGenderError()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: (Gender)999,
            Age: 25,
            WeightKg: 70.0,
            HeightCm: 170.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorCode == "InvalidGender" && e.ErrorMessage == "Gender must be either 'Male' or 'Female'.");
    }

    [Fact]
    public void Validate_InvalidActivityLevel_HasInvalidActivityLevelError()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 25,
            WeightKg: 70.0,
            HeightCm: 170.0,
            ActivityLevel: (ActivityLevel)999,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorCode == "InvalidActivityLevel" && e.ErrorMessage == "Activity level is not valid.");
    }

    [Fact]
    public void Validate_InvalidGoal_HasInvalidGoalError()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 25,
            WeightKg: 70.0,
            HeightCm: 170.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: (NutritionGoal)999
        );

        // Act
        var result = _validator.Validate(dto);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorCode == "InvalidGoal" && e.ErrorMessage == "Goal is not valid.");
    }
}
