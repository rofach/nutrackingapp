using Moq;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Tests.NutritionGoals;

public sealed class CalorieLimitAlertNotificationTests
{
    private const double DefaultDailyLimit = 2000.0;
    private static readonly DateOnly TestDate = new(2026, 11, 25);

    private readonly Mock<ICalorieAlertNotifier> _notifierMock = new();
    private readonly CalorieLimitMonitor _sut;

    public CalorieLimitAlertNotificationTests()
    {
        _notifierMock
            .Setup(n => n.Notify(It.IsAny<CalorieLimitAlert>()))
            .Returns(new CalorieAlertNotificationResult(true, "Alert sent"));

        _sut = new CalorieLimitMonitor(new EvaluateCalorieLimitDtoValidator(), _notifierMock.Object);
    }

    [Fact]
    public void Evaluate_WhenIntakeReachesEightyPercent_CallsNotifierOnce()
    {
        var dto = new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit, TestDate);

        var result = _sut.Evaluate(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(CalorieLimitStatus.Warning, result.Value.Status);
        Assert.True(result.Value.AlertSent);
        _notifierMock.Verify(n => n.Notify(It.IsAny<CalorieLimitAlert>()), Times.Once);
    }

    [Fact]
    public void Evaluate_WhenIntakeExceedsDailyLimit_CallsNotifierOnce()
    {
        var dto = new EvaluateCalorieLimitDto(2200.0, DefaultDailyLimit, TestDate);

        var result = _sut.Evaluate(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(CalorieLimitStatus.Exceeded, result.Value.Status);
        Assert.True(result.Value.AlertSent);
        _notifierMock.Verify(n => n.Notify(It.IsAny<CalorieLimitAlert>()), Times.Once);
    }

    [Fact]
    public void Evaluate_WhenWarningThresholdReached_PassesExactAlertArguments()
    {
        var dto = new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit, TestDate);

        var result = _sut.Evaluate(dto);

        Assert.True(result.IsSuccess);
        _notifierMock.Verify(
            n => n.Notify(It.Is<CalorieLimitAlert>(alert =>
                alert.Date == TestDate &&
                alert.Status == CalorieLimitStatus.Warning &&
                alert.ConsumedCalories == 1600.0 &&
                alert.DailyLimitCalories == DefaultDailyLimit &&
                alert.PercentageUsed == 80.0 &&
                alert.ExceededByCalories == 0.0)),
            Times.Once);
    }

    [Fact]
    public void Evaluate_WhenExceededThresholdReached_PassesExactAlertArguments()
    {
        var dto = new EvaluateCalorieLimitDto(2200.0, DefaultDailyLimit, TestDate);

        var result = _sut.Evaluate(dto);

        Assert.True(result.IsSuccess);
        _notifierMock.Verify(
            n => n.Notify(It.Is<CalorieLimitAlert>(alert =>
                alert.Date == TestDate &&
                alert.Status == CalorieLimitStatus.Exceeded &&
                alert.ConsumedCalories == 2200.0 &&
                alert.DailyLimitCalories == DefaultDailyLimit &&
                alert.PercentageUsed == 110.0 &&
                alert.ExceededByCalories == 200.0)),
            Times.Once);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1500.0)]
    [InlineData(1599.9)]
    public void Evaluate_WhenStatusIsNormal_NeverCallsNotifier(double consumedCalories)
    {
        var dto = new EvaluateCalorieLimitDto(consumedCalories, DefaultDailyLimit, TestDate);

        var result = _sut.Evaluate(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(CalorieLimitStatus.Normal, result.Value.Status);
        Assert.False(result.Value.AlertSent);
        _notifierMock.Verify(n => n.Notify(It.IsAny<CalorieLimitAlert>()), Times.Never);
    }

    [Fact]
    public void Evaluate_WhenValidationFails_NeverCallsNotifier()
    {
        var dto = new EvaluateCalorieLimitDto(1600.0, 0.0, TestDate);

        var result = _sut.Evaluate(dto);

        Assert.True(result.IsFailure);
        _notifierMock.Verify(n => n.Notify(It.IsAny<CalorieLimitAlert>()), Times.Never);
    }

    [Fact]
    public void Evaluate_WhenDtoIsNull_ReturnsValidationFailureAndNeverCallsNotifier()
    {
        var result = _sut.Evaluate(null!);

        Assert.True(result.IsFailure);
        _notifierMock.Verify(n => n.Notify(It.IsAny<CalorieLimitAlert>()), Times.Never);
    }

    [Fact]
    public void Evaluate_WhenAlertAlreadySentForDate_DoesNotNotifyAgainOnSameDay()
    {
        var firstEntry = new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit, TestDate);
        var secondEntry = new EvaluateCalorieLimitDto(2150.0, DefaultDailyLimit, TestDate);

        var firstResult = _sut.Evaluate(firstEntry);
        Assert.True(firstResult.IsSuccess);
        Assert.True(firstResult.Value.AlertSent);
        _notifierMock.Verify(n => n.Notify(It.IsAny<CalorieLimitAlert>()), Times.Once);

        _notifierMock.Invocations.Clear();

        var secondResult = _sut.Evaluate(secondEntry);

        Assert.True(secondResult.IsSuccess);
        Assert.Equal(CalorieLimitStatus.Exceeded, secondResult.Value.Status);
        Assert.False(secondResult.Value.AlertSent);
        _notifierMock.Verify(n => n.Notify(It.IsAny<CalorieLimitAlert>()), Times.Never);
    }

    [Fact]
    public void Evaluate_WhenAlertSentOnPreviousDay_NotifiesAgainOnNextDay()
    {
        var nextDay = TestDate.AddDays(1);
        var dayOneDto = new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit, TestDate);
        var dayTwoDto = new EvaluateCalorieLimitDto(1700.0, DefaultDailyLimit, nextDay);

        var firstResult = _sut.Evaluate(dayOneDto);
        var secondResult = _sut.Evaluate(dayTwoDto);

        Assert.True(firstResult.IsSuccess);
        Assert.True(firstResult.Value.AlertSent);
        Assert.True(secondResult.IsSuccess);
        Assert.True(secondResult.Value.AlertSent);
        _notifierMock.Verify(n => n.Notify(It.Is<CalorieLimitAlert>(a => a.Date == TestDate)), Times.Once);
        _notifierMock.Verify(n => n.Notify(It.Is<CalorieLimitAlert>(a => a.Date == nextDay)), Times.Once);
    }

    [Fact]
    public void Evaluate_WithStubReturningPredefinedResponse_PropagatesAlertMetadata()
    {
        var stub = new PredefinedResponseAlertNotifierStub(
            new CalorieAlertNotificationResult(true, "Push notification queued"));
        var monitor = new CalorieLimitMonitor(new EvaluateCalorieLimitDtoValidator(), stub);

        var result = monitor.Evaluate(new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit, TestDate));

        Assert.True(result.IsSuccess);
        Assert.Equal(CalorieLimitStatus.Warning, result.Value.Status);
        Assert.True(result.Value.AlertSent);
        Assert.Equal("Push notification queued", result.Value.AlertMessage);
    }

    [Fact]
    public void Evaluate_WithStubReturningSuppressedResponse_ReturnsNotSentAndAllowsSubsequentAttempt()
    {
        var stub = new PredefinedResponseAlertNotifierStub(
            new CalorieAlertNotificationResult(false, "Notification channel muted"));
        var monitor = new CalorieLimitMonitor(new EvaluateCalorieLimitDtoValidator(), stub);

        var firstResult = monitor.Evaluate(new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit, TestDate));
        var secondResult = monitor.Evaluate(new EvaluateCalorieLimitDto(1800.0, DefaultDailyLimit, TestDate));

        Assert.True(firstResult.IsSuccess);
        Assert.False(firstResult.Value.AlertSent);
        Assert.Equal("Notification channel muted", firstResult.Value.AlertMessage);
        Assert.True(secondResult.IsSuccess);
        Assert.False(secondResult.Value.AlertSent);
        Assert.Equal(2, stub.CallCount);
    }

    [Fact]
    public void Evaluate_WhenIntakeTransitionsFromNormalToWarningOnSameDay_CallsNotifierOnce()
    {
        var normalResult = _sut.Evaluate(new EvaluateCalorieLimitDto(1500.0, DefaultDailyLimit, TestDate));
        var warningResult = _sut.Evaluate(new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit, TestDate));

        Assert.True(normalResult.IsSuccess);
        Assert.False(normalResult.Value.AlertSent);
        Assert.True(warningResult.IsSuccess);
        Assert.Equal(CalorieLimitStatus.Warning, warningResult.Value.Status);
        Assert.True(warningResult.Value.AlertSent);
        _notifierMock.Verify(n => n.Notify(It.IsAny<CalorieLimitAlert>()), Times.Once);
    }

    [Fact]
    public void Evaluate_AtExactEightyPercentOfNonMultipleOfFiveLimit_TriggersWarningAndNotifiesOnce()
    {
        var dto = new EvaluateCalorieLimitDto(1332.8, 1666.0, TestDate);

        var result = _sut.Evaluate(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(CalorieLimitStatus.Warning, result.Value.Status);
        Assert.Equal(80.0, result.Value.PercentageUsed);
        Assert.True(result.Value.AlertSent);
        _notifierMock.Verify(n => n.Notify(It.IsAny<CalorieLimitAlert>()), Times.Once);
    }

    [Fact]
    public void Evaluate_WithStubThrowingException_HandlesErrorGracefullyAndPreservesDomainStatus()
    {
        var stub = new ThrowingAlertNotifierStub(new InvalidOperationException("Notification gateway unreachable"));
        var monitor = new CalorieLimitMonitor(new EvaluateCalorieLimitDtoValidator(), stub);

        var firstResult = monitor.Evaluate(new EvaluateCalorieLimitDto(1600.0, DefaultDailyLimit, TestDate));
        var retryResult = monitor.Evaluate(new EvaluateCalorieLimitDto(1700.0, DefaultDailyLimit, TestDate));

        Assert.True(firstResult.IsSuccess);
        Assert.Equal(CalorieLimitStatus.Warning, firstResult.Value.Status);
        Assert.Equal(80.0, firstResult.Value.PercentageUsed);
        Assert.Equal(0.0, firstResult.Value.ExceededByCalories);
        Assert.False(firstResult.Value.AlertSent);
        Assert.Equal("Alert notification delivery failed.", firstResult.Value.AlertMessage);
        Assert.True(retryResult.IsSuccess);
        Assert.Equal(2, stub.CallCount);
    }

    private sealed class PredefinedResponseAlertNotifierStub : ICalorieAlertNotifier
    {
        private readonly CalorieAlertNotificationResult _response;

        public int CallCount { get; private set; }

        public PredefinedResponseAlertNotifierStub(CalorieAlertNotificationResult response)
        {
            _response = response;
        }

        public CalorieAlertNotificationResult Notify(CalorieLimitAlert alert)
        {
            CallCount++;
            return _response;
        }
    }

    private sealed class ThrowingAlertNotifierStub : ICalorieAlertNotifier
    {
        private readonly Exception _exceptionToThrow;

        public int CallCount { get; private set; }

        public ThrowingAlertNotifierStub(Exception exceptionToThrow)
        {
            _exceptionToThrow = exceptionToThrow;
        }

        public CalorieAlertNotificationResult Notify(CalorieLimitAlert alert)
        {
            CallCount++;
            throw _exceptionToThrow;
        }
    }
}
