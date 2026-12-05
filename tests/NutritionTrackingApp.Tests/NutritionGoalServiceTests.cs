using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;
using Xunit;

namespace NutritionTrackingApp.Tests;

public class NutritionGoalServiceTests
{
    private readonly NutritionGoalService _sut;

    public NutritionGoalServiceTests()
    {
        var validator = new CalculateNutritionGoalDtoValidator();
        _sut = new NutritionGoalService(validator);
    }

    [Fact]
    public async Task CalculateGoals_TC01_MaleMaintenance_ReturnsCorrectValues()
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
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1805.0, result.Value.Bmr, 2);
        Assert.Equal(2797.8, result.Value.Tdee, 1);
        Assert.Equal(2797.8, result.Value.TargetCalories, 1);
        Assert.Equal(160.0, result.Value.ProteinGrams, 1);
        Assert.Equal(77.7, result.Value.FatGrams, 1);
        Assert.Equal(364.6, result.Value.CarbsGrams, 1);
    }

    [Fact]
    public async Task CalculateGoals_TC02_FemaleWeightLoss_ReturnsCorrectValues()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Female,
            Age: 30,
            WeightKg: 60.0,
            HeightCm: 165.0,
            ActivityLevel: ActivityLevel.LightlyActive,
            Goal: NutritionGoal.WeightLoss
        );

        // Act
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1320.25, result.Value.Bmr, 2);
        Assert.Equal(1815.3, result.Value.Tdee, 1);
        Assert.Equal(1315.3, result.Value.TargetCalories, 1);
        Assert.Equal(120.0, result.Value.ProteinGrams, 1);
        Assert.Equal(36.5, result.Value.FatGrams, 1);
        Assert.Equal(126.7, result.Value.CarbsGrams, 1);
    }

    [Fact]
    public async Task CalculateGoals_TC03_WeightLoss_ClampsTo1200KcalMinimum()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Female,
            Age: 55,
            WeightKg: 50.0,
            HeightCm: 155.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.WeightLoss
        );

        // Act
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1032.75, result.Value.Bmr, 2);
        Assert.Equal(1239.3, result.Value.Tdee, 1);
        Assert.Equal(1200.0, result.Value.TargetCalories, 1);
        Assert.Equal(100.0, result.Value.ProteinGrams, 1);
        Assert.Equal(33.3, result.Value.FatGrams, 1);
        Assert.Equal(125.1, result.Value.CarbsGrams, 1);
    }

    [Fact]
    public async Task CalculateGoals_TC04_MaleWeightGain_ReturnsCorrectValues()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 20,
            WeightKg: 70.0,
            HeightCm: 175.0,
            ActivityLevel: ActivityLevel.VeryActive,
            Goal: NutritionGoal.WeightGain
        );

        // Act
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1698.75, result.Value.Bmr, 2);
        Assert.Equal(2930.3, result.Value.Tdee, 1);
        Assert.Equal(3230.3, result.Value.TargetCalories, 1);
        Assert.Equal(140.0, result.Value.ProteinGrams, 1);
        Assert.Equal(89.7, result.Value.FatGrams, 1);
        Assert.Equal(465.8, result.Value.CarbsGrams, 1);
    }

    [Fact]
    public async Task CalculateGoals_TC06_HighWeightDeficit_ClampsCarbsToZero()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Female,
            Age: 80,
            WeightKg: 180.0,
            HeightCm: 120.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.WeightLoss
        );

        // Act
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1989.0, result.Value.Bmr, 2);
        Assert.Equal(2386.8, result.Value.Tdee, 1);
        Assert.Equal(1886.8, result.Value.TargetCalories, 1);
        Assert.Equal(360.0, result.Value.ProteinGrams, 1);
        Assert.Equal(52.4, result.Value.FatGrams, 1);
        Assert.Equal(0.0, result.Value.CarbsGrams, 1);
    }

    [Theory]
    [InlineData(180.0, 50.0)]
    [InlineData(200.0, 120.0)]
    [InlineData(400.0, 150.0)]
    public async Task CalculateGoals_HighWeightWeightLoss_CarbsNeverNegative(double weightKg, double heightCm)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Female,
            Age: 80,
            WeightKg: weightKg,
            HeightCm: heightCm,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.WeightLoss
        );

        // Act
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.Value.CarbsGrams >= 0);
    }

    [Fact]
    public async Task CalculateGoals_BoundaryUpperWeightAndHeight_ReturnsSuccessResult()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 30,
            WeightKg: 400.0,
            HeightCm: 260.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.Value.TargetCalories > 0);
    }

    [Fact]
    public async Task CalculateGoals_WeightAboveUpperBound_ReturnsValidationFailure()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 25,
            WeightKg: 400.1,
            HeightCm: 170.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("InvalidWeight", result.Error.Code);
        Assert.Equal("Weight must be at most 400 kg.", result.Error.Message);
    }

    [Fact]
    public async Task CalculateGoals_HeightAboveUpperBound_ReturnsValidationFailure()
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: 25,
            WeightKg: 70.0,
            HeightCm: 260.1,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("InvalidHeight", result.Error.Code);
        Assert.Equal("Height must be at most 260 cm.", result.Error.Message);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(120)]
    public async Task CalculateGoals_BoundaryAge_ReturnsSuccessResult(int age)
    {
        // Arrange
        var dto = new CalculateNutritionGoalDto(
            Gender: Gender.Male,
            Age: age,
            WeightKg: 70.0,
            HeightCm: 170.0,
            ActivityLevel: ActivityLevel.Sedentary,
            Goal: NutritionGoal.Maintenance
        );

        // Act
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.Value.TargetCalories > 0);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(9)]
    [InlineData(121)]
    [InlineData(130)]
    public async Task CalculateGoals_InvalidAge_ReturnsValidationFailure(int invalidAge)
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
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("InvalidAge", result.Error.Code);
        Assert.Equal("Age must be between 10 and 120.", result.Error.Message);
    }

    [Theory]
    [InlineData(19.9)]
    [InlineData(10.0)]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(-0.1)]
    public async Task CalculateGoals_InvalidWeight_ReturnsValidationFailure(double invalidWeight)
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
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("InvalidWeight", result.Error.Code);
        Assert.Equal("Weight must be at least 20 kg.", result.Error.Message);
    }

    [Theory]
    [InlineData(49.9)]
    [InlineData(30.0)]
    [InlineData(0.0)]
    [InlineData(-10.0)]
    public async Task CalculateGoals_InvalidHeight_ReturnsValidationFailure(double invalidHeight)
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
        var result = await _sut.CalculateGoalsAsync(dto);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("InvalidHeight", result.Error.Code);
        Assert.Equal("Height must be at least 50 cm.", result.Error.Message);
    }
}
