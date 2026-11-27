using FluentValidation;
using NutritionTrackingApp.Application.DTOs.Recipes;
using NutritionTrackingApp.Application.Products;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Application.Services.Recipes;

public interface IRecipeService
{
    Task<Result<IReadOnlyList<RecipeDto>>> SearchByIngredientsAsync(
        SearchRecipesByIngredientsQueryDto queryDto,
        CancellationToken cancellationToken = default);
}

public class RecipeService : IRecipeService
{
    private readonly IFoodExternalAdapter _externalAdapter;
    private readonly IValidator<SearchRecipesByIngredientsQueryDto> _validator;

    public RecipeService(
        IFoodExternalAdapter externalAdapter,
        IValidator<SearchRecipesByIngredientsQueryDto> validator)
    {
        _externalAdapter = externalAdapter;
        _validator = validator;
    }

    public async Task<Result<IReadOnlyList<RecipeDto>>> SearchByIngredientsAsync(
        SearchRecipesByIngredientsQueryDto queryDto,
        CancellationToken cancellationToken = default)
    {
        if (queryDto is null)
            return Result.Failure<IReadOnlyList<RecipeDto>>(Error.Validation("Query", "Query parameters are required."));

        var validationResult = await _validator.ValidateAsync(queryDto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<IReadOnlyList<RecipeDto>>(
                Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var ingredients = queryDto.Ingredients
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return await _externalAdapter.SearchRecipesByIngredientsAsync(ingredients, queryDto.Limit, cancellationToken);
    }
}
