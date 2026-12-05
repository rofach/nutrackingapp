using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.Analytics;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Tests.Analytics;

public class AnalyticsControllerTests
{
    private readonly Mock<IWeightTrackingService> _weightServiceMock = new();
    private readonly Mock<IAnalyticsService> _analyticsServiceMock = new();
    private readonly AnalyticsController _sut;

    public AnalyticsControllerTests()
    {
        _sut = new AnalyticsController(_weightServiceMock.Object, _analyticsServiceMock.Object);
    }

    [Fact]
    public async Task CreateWeightEntry_WithValidDto_Returns201Created()
    {
        var dto = new CreateWeightEntryDto(74.5, new DateOnly(2026, 12, 5), "Morning");
        var response = new WeightEntryResponseDto(Guid.NewGuid(), new DateOnly(2026, 12, 5), 74.5, "Morning", DateTime.UtcNow);
        _weightServiceMock
            .Setup(s => s.CreateEntryAsync(dto, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var actionResult = await _sut.CreateWeightEntry(dto, CancellationToken.None);

        var created = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        Assert.Equal(response, created.Value);
    }

    [Fact]
    public async Task DeleteWeightEntry_WhenFound_Returns204NoContent()
    {
        var id = Guid.NewGuid();
        _weightServiceMock
            .Setup(s => s.DeleteEntryAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var actionResult = await _sut.DeleteWeightEntry(id, CancellationToken.None);

        Assert.IsType<NoContentResult>(actionResult);
    }

    [Fact]
    public async Task DeleteWeightEntry_WhenNotFound_Returns404NotFound()
    {
        var id = Guid.NewGuid();
        _weightServiceMock
            .Setup(s => s.DeleteEntryAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("WeightEntryNotFound", "Not found")));

        var actionResult = await _sut.DeleteWeightEntry(id, CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(actionResult);
        Assert.Equal(StatusCodes.Status404NotFound, notFound.StatusCode);
    }

    [Fact]
    public async Task GetWeightDynamics_WhenStartDateGreaterThanEndDate_Returns400BadRequest()
    {
        var start = new DateOnly(2026, 12, 10);
        var end = new DateOnly(2026, 12, 1);
        _weightServiceMock
            .Setup(s => s.GetWeightDynamicsAsync(new GetWeightDynamicsQueryDto(start, end), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<WeightDynamicsDto>(Error.Validation("StartDate", "StartDate must be less than or equal to EndDate.")));

        var actionResult = await _sut.GetWeightDynamics(start, end, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }

    [Fact]
    public async Task GetPeriodReport_WhenStartDateGreaterThanEndDate_Returns400BadRequest()
    {
        var start = new DateOnly(2026, 12, 10);
        var end = new DateOnly(2026, 12, 1);
        _analyticsServiceMock
            .Setup(s => s.GetPeriodReportAsync(new GetPeriodReportQueryDto(start, end, 2000), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PeriodAnalyticsReportDto>(Error.Validation("StartDate", "StartDate must be less than or equal to EndDate.")));

        var actionResult = await _sut.GetPeriodReport(start, end, 2000, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }

    [Fact]
    public async Task GetDailyReport_WhenValid_Returns200Ok()
    {
        var date = new DateOnly(2026, 12, 5);
        var expected = new DailyAnalyticsReportDto(
            date,
            new NutritionPlanProgressDto(1800, 2000, 90.0, 120, 150, 80.0, 60, 60, 100.0, 195, 220, 88.6),
            [],
            new WaterBalanceSummaryDto(2000, 2000, 2000, 100.0, 1, 1),
            null,
            new MetabolicSafetyDto(MetabolicStatus.WithinNorm, 1800, 1700, 1020, 2300, false, null));
        _analyticsServiceMock
            .Setup(s => s.GetDailyReportAsync(new GetDailyReportQueryDto(date, 2000), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(expected));

        var actionResult = await _sut.GetDailyReport(date, 2000, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Equal(expected, ok.Value);
    }
}
