using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Api.Common;
using NutritionTrackingApp.Application.DTOs.Recipes;
using NutritionTrackingApp.Application.Services.Recipes;

namespace NutritionTrackingApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/recipes")]
public class RecipesController : ControllerBase
{
    private readonly IRecipeService _recipeService;

    public RecipesController(IRecipeService recipeService)
    {
        _recipeService = recipeService;
    }

    [HttpGet("by-ingredients")]
    [ProducesResponseType(typeof(IReadOnlyList<RecipeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<RecipeDto>>> SearchByIngredients(
        [FromQuery] string? ingredients,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await _recipeService.SearchByIngredientsAsync(
            new SearchRecipesByIngredientsQueryDto(ingredients ?? string.Empty, limit),
            cancellationToken);
        return result.ToActionResult();
    }
}
