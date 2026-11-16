using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Api.Common;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;

namespace NutritionTrackingApp.Api.Controllers;

[ApiController]
[Route("api/v1/nutrition-goals")]
public class NutritionGoalsController : ControllerBase
{
    private readonly INutritionGoalService _nutritionGoalService;

    public NutritionGoalsController(INutritionGoalService nutritionGoalService)
    {
        _nutritionGoalService = nutritionGoalService;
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
}
