using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.NutritionGoals;

public class CalorieLimitMonitorTests
{
    private const double DefaultDailyLimit = 2000.0;
    private readonly CalorieLimitMonitor _monitor;

    public CalorieLimitMonitorTests()
    {
        _monitor = new CalorieLimitMonitor();
    }

    [Theory]
    [InlineData(0.0, DefaultDailyLimit, CalorieLimitStatus.Normal)]
    [InlineData(1500.0, DefaultDailyLimit, CalorieLimitStatus.Normal)]
    [InlineData(1599.0, DefaultDailyLimit, CalorieLimitStatus.Normal)]
    [InlineData(1599.9, DefaultDailyLimit, CalorieLimitStatus.Normal)]
    [InlineData(1600.0, DefaultDailyLimit, CalorieLimitStatus.Warning)]
    [InlineData(1850.0, DefaultDailyLimit, CalorieLimitStatus.Warning)]
    [InlineData(2000.0, DefaultDailyLimit, CalorieLimitStatus.Warning)]
    [InlineData(2000.1, DefaultDailyLimit, CalorieLimitStatus.Exceeded)]
    [InlineData(2001.0, DefaultDailyLimit, CalorieLimitStatus.Exceeded)]
    [InlineData(3200.0, DefaultDailyLimit, CalorieLimitStatus.Exceeded)]
    public void Evaluate_BoundaryCalories_ReturnsExpectedStatus(
        double consumedCalories,
        double dailyLimitCalories,
        CalorieLimitStatus expectedStatus)
    {
        // Arrange
        var dto = new EvaluateCalorieLimitDto(consumedCalories, dailyLimitCalories);

        // Act
        var result = _monitor.Evaluate(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(expectedStatus, result.Value.Status);
    }

    [Theory]
    [InlineData(1500.0, DefaultDailyLimit, 0.0)]
    [InlineData(2000.0, DefaultDailyLimit, 0.0)]
    [InlineData(2000.1, DefaultDailyLimit, 0.1)]
    [InlineData(2001.0, DefaultDailyLimit, 1.0)]
    public void Evaluate_ValidCalories_CalculatesExceededByCalories(
        double consumedCalories,
        double dailyLimitCalories,
        double expectedExceededBy)
    {
        // Arrange
        var dto = new EvaluateCalorieLimitDto(consumedCalories, dailyLimitCalories);

        // Act
        var result = _monitor.Evaluate(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(expectedExceededBy, result.Value.ExceededByCalories);
    }

    [Fact]
    public void Evaluate_AtEightyPercentBoundary_ReturnsEightyPercentUsed()
    {
        // Arrange
        var dto = new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit);

        // Act
        var result = _monitor.Evaluate(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(80.0, result.Value.PercentageUsed);
    }
}
