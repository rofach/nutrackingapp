using Moq;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Tests.NutritionGoals;

public class CalorieLimitMonitorTests
{
    private const double DefaultDailyLimit = 2000.0;
    private readonly CalorieLimitMonitor _monitor;

    public CalorieLimitMonitorTests()
    {
        var notifierMock = new Mock<ICalorieAlertNotifier>();
        notifierMock
            .Setup(n => n.Notify(It.IsAny<CalorieLimitAlert>()))
            .Returns(new CalorieAlertNotificationResult(true, "Alert sent"));

        _monitor = new CalorieLimitMonitor(new EvaluateCalorieLimitDtoValidator(), notifierMock.Object);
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
        var dto = new EvaluateCalorieLimitDto(consumedCalories, dailyLimitCalories);

        var result = _monitor.Evaluate(dto);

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
        var dto = new EvaluateCalorieLimitDto(consumedCalories, dailyLimitCalories);

        var result = _monitor.Evaluate(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedExceededBy, result.Value.ExceededByCalories);
    }

    [Fact]
    public void Evaluate_AtEightyPercentBoundary_ReturnsEightyPercentUsed()
    {
        var dto = new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit);

        var result = _monitor.Evaluate(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(80.0, result.Value.PercentageUsed);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-100.0)]
    [InlineData(-500.0)]
    public void Evaluate_NonPositiveDailyLimit_ReturnsValidationFailure(double dailyLimitCalories)
    {
        var dto = new EvaluateCalorieLimitDto(1000.0, dailyLimitCalories);

        var result = _monitor.Evaluate(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("InvalidDailyLimit", result.Error.Code);
        Assert.Equal("Ліміт повинен бути більше нуля", result.Error.Message);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(-1.0)]
    [InlineData(-250.0)]
    public void Evaluate_NegativeConsumedCalories_ReturnsValidationFailure(double consumedCalories)
    {
        var dto = new EvaluateCalorieLimitDto(consumedCalories, DefaultDailyLimit);

        var result = _monitor.Evaluate(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("InvalidConsumedCalories", result.Error.Code);
    }

    [Fact]
    public void Evaluate_ZeroDailyLimit_AccessingResultValueThrowsInvalidOperationException()
    {
        var dto = new EvaluateCalorieLimitDto(500.0, 0.0);

        var result = _monitor.Evaluate(dto);

        Assert.Throws<InvalidOperationException>(() => _ = result.Value);
    }

    [Fact]
    public void Evaluate_NegativeConsumedCalories_AccessingResultValueThrowsInvalidOperationException()
    {
        var dto = new EvaluateCalorieLimitDto(-10.0, DefaultDailyLimit);

        var result = _monitor.Evaluate(dto);

        Assert.Throws<InvalidOperationException>(() => _ = result.Value);
    }
}
