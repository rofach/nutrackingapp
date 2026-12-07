using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Api.Common;
using NutritionTrackingApp.Application.AiRecommendations;

namespace NutritionTrackingApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/ai")]
public class AiRecommendationsController : ControllerBase
{
    private readonly IAiRecommendationService _aiRecommendationService;

    public AiRecommendationsController(IAiRecommendationService aiRecommendationService)
    {
        _aiRecommendationService = aiRecommendationService;
    }

    [HttpGet("context")]
    [ProducesResponseType(typeof(AiNutritionContextSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AiNutritionContextSummaryDto>> GetContext(
        [FromQuery] int contextDays = 7,
        CancellationToken cancellationToken = default)
    {
        var result = await _aiRecommendationService.GetContextSummaryAsync(contextDays, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("chat")]
    [ProducesResponseType(typeof(AiChatResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AiChatResponseDto>> Chat(
        [FromBody] AiChatRequestDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _aiRecommendationService.ChatAsync(dto, cancellationToken);
        return result.ToActionResult();
    }
}
