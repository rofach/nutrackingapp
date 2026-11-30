using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Api.Common;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;

namespace NutritionTrackingApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/nutrition-goals")]
public class NutritionGoalsController : ControllerBase
{
    private readonly INutritionGoalService _nutritionGoalService;
    private readonly ICalorieLimitMonitor _calorieLimitMonitor;

    public NutritionGoalsController(
        INutritionGoalService nutritionGoalService,
        ICalorieLimitMonitor calorieLimitMonitor)
    {
        _nutritionGoalService = nutritionGoalService;
        _calorieLimitMonitor = calorieLimitMonitor;
    }

    [HttpPost("calculate")]
    [ProducesResponseType(typeof(NutritionGoalResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<NutritionGoalResultDto>> Calculate(
        [FromBody] CalculateNutritionGoalDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _nutritionGoalService.CalculateGoalsAsync(dto, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("calorie-limit/evaluate")]
    [ProducesResponseType(typeof(CalorieLimitStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<CalorieLimitStatusDto> EvaluateCalorieLimit([FromBody] EvaluateCalorieLimitDto dto)
    {
        var result = _calorieLimitMonitor.Evaluate(dto);
        return result.ToActionResult();
    }
}
