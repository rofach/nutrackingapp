using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Api.Common;
using NutritionTrackingApp.Application.WaterTracking;

namespace NutritionTrackingApp.Api.WaterTracking;

[ApiController]
[Authorize]
[Route("api/v1/water-tracking")]
public class WaterTrackingController : ControllerBase
{
    private readonly IWaterTrackingService _waterTrackingService;

    public WaterTrackingController(IWaterTrackingService waterTrackingService)
    {
        _waterTrackingService = waterTrackingService;
    }

    [HttpPost("entries")]
    [ProducesResponseType(typeof(WaterIntakeEntryResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<WaterIntakeEntryResponseDto>> CreateEntry(
        [FromBody] CreateWaterIntakeEntryDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _waterTrackingService.CreateEntryAsync(dto, cancellationToken);
        return result.ToCreatedResult();
    }

    [HttpDelete("entries/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteEntry(Guid id, CancellationToken cancellationToken)
    {
        var result = await _waterTrackingService.DeleteEntryAsync(id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("progress")]
    [ProducesResponseType(typeof(DailyWaterProgressDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DailyWaterProgressDto>> GetDailyProgress(
        [FromQuery] DateOnly? date = null,
        [FromQuery] int dailyGoalMl = 2000,
        CancellationToken cancellationToken = default)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var result = await _waterTrackingService.GetDailyProgressAsync(
            new GetDailyWaterProgressQueryDto(targetDate, dailyGoalMl),
            cancellationToken);
        return result.ToActionResult();
    }
}
