using NutritionTrackingApp.Application.Users;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.Users;

public class UpdateUserProfileDtoValidatorTests
{
    private readonly UpdateUserProfileDtoValidator _validator = new();

    [Theory]
    [InlineData(AnthropometryConstants.MinHeightCm)]
    [InlineData(AnthropometryConstants.MaxHeightCm)]
    public void Validate_BoundaryHeight_ReturnsValidResult(double validHeight)
    {
        var dto = CreateValidDto(heightCm: validHeight);

        var result = _validator.Validate(dto);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(49.9)]
    [InlineData(260.1)]
    [InlineData(270.0)]
    public void Validate_InvalidHeight_ReturnsValidationError(double invalidHeight)
    {
        var dto = CreateValidDto(heightCm: invalidHeight);

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e =>
            e.PropertyName == nameof(UpdateUserProfileDto.HeightCm) &&
            e.ErrorMessage == $"Height must be between {AnthropometryConstants.MinHeightCm} and {AnthropometryConstants.MaxHeightCm} cm.");
    }

    [Theory]
    [InlineData(AnthropometryConstants.MinWeightKg)]
    [InlineData(AnthropometryConstants.MaxWeightKg)]
    public void Validate_BoundaryWeight_ReturnsValidResult(double validWeight)
    {
        var dto = CreateValidDto(weightKg: validWeight);

        var result = _validator.Validate(dto);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(19.9)]
    [InlineData(0.0)]
    [InlineData(400.1)]
    public void Validate_InvalidWeight_ReturnsValidationError(double invalidWeight)
    {
        var dto = CreateValidDto(weightKg: invalidWeight);

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e =>
            e.PropertyName == nameof(UpdateUserProfileDto.WeightKg) &&
            e.ErrorMessage == $"Weight must be between {AnthropometryConstants.MinWeightKg} and {AnthropometryConstants.MaxWeightKg} kg.");
    }

    [Theory]
    [InlineData(AnthropometryConstants.MinAge)]
    [InlineData(AnthropometryConstants.MaxAge)]
    public void Validate_BoundaryAge_ReturnsValidResult(int validAge)
    {
        var dto = CreateValidDto(age: validAge);

        var result = _validator.Validate(dto);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(121)]
    public void Validate_InvalidAge_ReturnsValidationError(int invalidAge)
    {
        var dto = CreateValidDto(age: invalidAge);

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e =>
            e.PropertyName == nameof(UpdateUserProfileDto.Age) &&
            e.ErrorMessage == $"Age must be between {AnthropometryConstants.MinAge} and {AnthropometryConstants.MaxAge}.");
    }

    private static UpdateUserProfileDto CreateValidDto(
        int? age = 25,
        double? heightCm = 175.0,
        double? weightKg = 70.0) =>
        new(
            "Test User",
            age,
            Gender.Male,
            heightCm,
            weightKg,
            ActivityLevel.ModeratelyActive,
            NutritionGoal.Maintenance,
            Array.Empty<DietaryRestriction>());
}
