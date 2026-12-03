using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.WaterTracking;
using NutritionTrackingApp.Application.WaterTracking;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Tests.WaterTracking;

public class WaterTrackingControllerTests
{
    private static readonly DateOnly TestDate = new(2026, 12, 3);

    private readonly Mock<IWaterTrackingService> _serviceMock = new();
    private readonly WaterTrackingController _sut;

    public WaterTrackingControllerTests()
    {
        _sut = new WaterTrackingController(_serviceMock.Object);
    }

    [Fact]
    public async Task CreateEntry_WithValidData_Returns201CreatedWithEntry()
    {
        var request = new CreateWaterIntakeEntryDto(AmountMl: 250, Date: TestDate);
        var created = new WaterIntakeEntryResponseDto(
            Guid.NewGuid(),
            250,
            TestDate,
            new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc));

        _serviceMock
            .Setup(s => s.CreateEntryAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(created));

        var actionResult = await _sut.CreateEntry(request, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status201Created, objectResult.StatusCode);
        Assert.Equal(created, objectResult.Value);
    }

    [Fact]
    public async Task CreateEntry_WhenValidationFails_Returns400BadRequest()
    {
        var request = new CreateWaterIntakeEntryDto(AmountMl: 0, Date: TestDate);
        _serviceMock
            .Setup(s => s.CreateEntryAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<WaterIntakeEntryResponseDto>(
                Error.Validation("AmountMl", "Water amount must be greater than 0 ml.")));

        var actionResult = await _sut.CreateEntry(request, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }

    [Fact]
    public async Task DeleteEntry_WhenEntryExists_Returns204NoContent()
    {
        var id = Guid.NewGuid();
        _serviceMock
            .Setup(s => s.DeleteEntryAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var actionResult = await _sut.DeleteEntry(id, CancellationToken.None);

        var noContent = Assert.IsType<NoContentResult>(actionResult);
        Assert.Equal(StatusCodes.Status204NoContent, noContent.StatusCode);
    }

    [Fact]
    public async Task DeleteEntry_WhenEntryNotFound_Returns404NotFound()
    {
        var id = Guid.NewGuid();
        _serviceMock
            .Setup(s => s.DeleteEntryAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(
                Error.NotFound("WaterIntakeEntryNotFound", "Water intake entry was not found.")));

        var actionResult = await _sut.DeleteEntry(id, CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(actionResult);
        Assert.Equal(StatusCodes.Status404NotFound, notFound.StatusCode);
    }

    [Fact]
    public async Task GetDailyProgress_WithValidQuery_Returns200OkWithProgress()
    {
        var expectedProgress = new DailyWaterProgressDto(
            TestDate,
            [
                new WaterIntakeEntryResponseDto(
                    Guid.NewGuid(),
                    500,
                    TestDate,
                    new DateTime(2026, 12, 3, 11, 0, 0, DateTimeKind.Utc))
            ],
            TotalAmountMl: 500,
            DailyGoalMl: 2000,
            ProgressPercent: 25.0,
            RemainingMl: 1500);

        _serviceMock
            .Setup(s => s.GetDailyProgressAsync(
                new GetDailyWaterProgressQueryDto(TestDate, 2000),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(expectedProgress));

        var actionResult = await _sut.GetDailyProgress(TestDate, 2000, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal(expectedProgress, okResult.Value);
    }

    [Fact]
    public async Task GetDailyProgress_WhenValidationFails_Returns400BadRequest()
    {
        _serviceMock
            .Setup(s => s.GetDailyProgressAsync(
                new GetDailyWaterProgressQueryDto(TestDate, 0),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<DailyWaterProgressDto>(
                Error.Validation("DailyGoalMl", "Daily water goal must be between 1 and 20000 ml.")));

        var actionResult = await _sut.GetDailyProgress(TestDate, 0, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }
}
