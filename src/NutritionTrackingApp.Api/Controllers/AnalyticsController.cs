using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Api.Common;
using NutritionTrackingApp.Application.Analytics;

namespace NutritionTrackingApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/analytics")]
public class AnalyticsController : ControllerBase
{
    private readonly IWeightTrackingService _weightTrackingService;
    private readonly IAnalyticsService _analyticsService;

    public AnalyticsController(
        IWeightTrackingService weightTrackingService,
        IAnalyticsService analyticsService)
    {
        _weightTrackingService = weightTrackingService;
        _analyticsService = analyticsService;
    }

    [HttpPost("weight")]
    [ProducesResponseType(typeof(WeightEntryResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<WeightEntryResponseDto>> CreateWeightEntry(
        [FromBody] CreateWeightEntryDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _weightTrackingService.CreateEntryAsync(dto, cancellationToken);
        return result.ToCreatedResult();
    }

    [HttpDelete("weight/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteWeightEntry(Guid id, CancellationToken cancellationToken)
    {
        var result = await _weightTrackingService.DeleteEntryAsync(id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("weight")]
    [ProducesResponseType(typeof(WeightDynamicsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<WeightDynamicsDto>> GetWeightDynamics(
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        CancellationToken cancellationToken = default)
    {
        var effectiveEnd = endDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var effectiveStart = startDate ?? effectiveEnd.AddDays(-29);
        var result = await _weightTrackingService.GetWeightDynamicsAsync(
            new GetWeightDynamicsQueryDto(effectiveStart, effectiveEnd),
            cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("reports/daily")]
    [ProducesResponseType(typeof(DailyAnalyticsReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DailyAnalyticsReportDto>> GetDailyReport(
        [FromQuery] DateOnly? date = null,
        [FromQuery] int dailyWaterGoalMl = 2000,
        CancellationToken cancellationToken = default)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var result = await _analyticsService.GetDailyReportAsync(
            new GetDailyReportQueryDto(targetDate, dailyWaterGoalMl),
            cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("reports/period")]
    [ProducesResponseType(typeof(PeriodAnalyticsReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodAnalyticsReportDto>> GetPeriodReport(
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        [FromQuery] int dailyWaterGoalMl = 2000,
        CancellationToken cancellationToken = default)
    {
        var effectiveEnd = endDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var effectiveStart = startDate ?? effectiveEnd.AddDays(-6);
        var result = await _analyticsService.GetPeriodReportAsync(
            new GetPeriodReportQueryDto(effectiveStart, effectiveEnd, dailyWaterGoalMl),
            cancellationToken);
        return result.ToActionResult();
    }
}
