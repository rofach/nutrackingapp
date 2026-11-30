using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.NutritionGoals;

public class NutritionGoalsControllerTests
{
    private readonly Mock<INutritionGoalService> _goalServiceMock = new();
    private readonly Mock<ICalorieLimitMonitor> _monitorMock = new();
    private readonly NutritionGoalsController _sut;

    public NutritionGoalsControllerTests()
    {
        _sut = new NutritionGoalsController(_goalServiceMock.Object, _monitorMock.Object);
    }

    [Fact]
    public async Task Calculate_WithValidDto_Returns200OkWithResult()
    {
        var dto = new CalculateNutritionGoalDto(Gender.Male, 28, 80, 180, ActivityLevel.ModeratelyActive, NutritionGoal.Maintenance);
        var expected = new NutritionGoalResultDto(1780, 2759, 2759, 172, 92, 310);

        _goalServiceMock
            .Setup(s => s.CalculateGoalsAsync(dto, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(expected));

        var actionResult = await _sut.Calculate(dto, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal(expected, okResult.Value);
    }

    [Fact]
    public async Task Calculate_WhenValidationFails_Returns400BadRequest()
    {
        var dto = new CalculateNutritionGoalDto(Gender.Male, -5, 80, 180, ActivityLevel.Sedentary, NutritionGoal.Maintenance);

        _goalServiceMock
            .Setup(s => s.CalculateGoalsAsync(dto, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<NutritionGoalResultDto>(Error.Validation("Age", "Age must be positive.")));

        var actionResult = await _sut.Calculate(dto, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }

    [Fact]
    public void EvaluateCalorieLimit_WithValidDto_Returns200OkWithStatus()
    {
        var dto = new EvaluateCalorieLimitDto(1800, 2000, new DateOnly(2026, 11, 30));
        var expected = new CalorieLimitStatusDto(
            CalorieLimitStatus.Warning,
            1800,
            2000,
            90,
            0,
            true,
            "Approaching daily calorie limit.");

        _monitorMock
            .Setup(m => m.Evaluate(dto))
            .Returns(Result.Success(expected));

        var actionResult = _sut.EvaluateCalorieLimit(dto);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal(expected, okResult.Value);
    }

    [Fact]
    public void EvaluateCalorieLimit_WhenValidationFails_Returns400BadRequest()
    {
        var dto = new EvaluateCalorieLimitDto(-100, 2000);

        _monitorMock
            .Setup(m => m.Evaluate(dto))
            .Returns(Result.Failure<CalorieLimitStatusDto>(Error.Validation("ConsumedCalories", "Cannot be negative.")));

        var actionResult = _sut.EvaluateCalorieLimit(dto);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }
}
