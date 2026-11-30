using Microsoft.Extensions.Logging;
using Moq;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;
using NutritionTrackingApp.Infrastructure.Notifications;

namespace NutritionTrackingApp.Tests.NutritionGoals;

public class LoggingCalorieAlertNotifierTests
{
    [Fact]
    public void Constructor_WithNullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new LoggingCalorieAlertNotifier(null!));
    }

    [Fact]
    public void Notify_WithNullAlert_ThrowsArgumentNullException()
    {
        var loggerMock = new Mock<ILogger<LoggingCalorieAlertNotifier>>();
        var sut = new LoggingCalorieAlertNotifier(loggerMock.Object);

        Assert.Throws<ArgumentNullException>(() => sut.Notify(null!));
    }

    [Fact]
    public void Notify_WithValidAlert_LogsInformationAndReturnsSuccessResult()
    {
        var loggerMock = new Mock<ILogger<LoggingCalorieAlertNotifier>>();
        var sut = new LoggingCalorieAlertNotifier(loggerMock.Object);
        var alert = new CalorieLimitAlert(
            new DateOnly(2026, 11, 30),
            CalorieLimitStatus.Exceeded,
            2300,
            2000,
            115.0,
            300.0);

        var result = sut.Notify(alert);

        Assert.True(result.IsSent);
        Assert.Equal("Alert logged.", result.Message);
        loggerMock.Verify(
            l => l.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
