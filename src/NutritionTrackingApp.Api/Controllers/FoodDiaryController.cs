using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Api.Common;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services.FoodDiary;

namespace NutritionTrackingApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/food-diary")]
public class FoodDiaryController : ControllerBase
{
    private readonly IFoodDiaryService _foodDiaryService;

    public FoodDiaryController(IFoodDiaryService foodDiaryService)
    {
        _foodDiaryService = foodDiaryService;
    }

    [HttpGet("entries")]
    [ProducesResponseType(typeof(IReadOnlyList<FoodDiaryEntryResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<FoodDiaryEntryResponseDto>>> GetEntries(
        [FromQuery] DateOnly? date = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _foodDiaryService.GetEntriesAsync(
            new GetFoodDiaryEntriesQueryDto(date, from, to),
            cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("entries")]
    [ProducesResponseType(typeof(FoodDiaryEntryResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FoodDiaryEntryResponseDto>> CreateEntry(
        [FromBody] CreateFoodDiaryEntryDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _foodDiaryService.CreateEntryAsync(dto, cancellationToken);
        return result.ToCreatedResult();
    }

    [HttpPut("entries/{id:guid}")]
    [ProducesResponseType(typeof(FoodDiaryEntryResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FoodDiaryEntryResponseDto>> UpdateEntry(
        Guid id,
        [FromBody] UpdateFoodDiaryEntryDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _foodDiaryService.UpdateEntryAsync(id, dto, cancellationToken);
        return result.ToActionResult();
    }

    [HttpDelete("entries/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteEntry(Guid id, CancellationToken cancellationToken)
    {
        var result = await _foodDiaryService.DeleteEntryAsync(id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost("meals/duplicate")]
    [ProducesResponseType(typeof(IReadOnlyList<FoodDiaryEntryResponseDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<FoodDiaryEntryResponseDto>>> DuplicateMeal(
        [FromBody] DuplicateMealDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _foodDiaryService.DuplicateMealAsync(dto, cancellationToken);
        return result.ToCreatedResult();
    }
}
