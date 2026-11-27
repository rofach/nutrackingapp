using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.DTOs.Recipes;
using NutritionTrackingApp.Application.Products;
using NutritionTrackingApp.Application.Services.Recipes;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.Recipes;

public class RecipeServiceAndControllerTests
{
    [Fact]
    public async Task RecipeService_WithValidIngredients_SplitsTrimsAndDelegatesToAdapter()
    {
        var adapterMock = new Mock<IFoodExternalAdapter>();
        IReadOnlyList<RecipeDto> expected =
        [
            new RecipeDto("spoonacular:1", "Chicken Salad", null, ["chicken", "tomato"], ["lettuce"], ProductSource.Spoonacular)
        ];

        adapterMock
            .Setup(a => a.SearchRecipesByIngredientsAsync(
                It.Is<IReadOnlyList<string>>(list => list.Count == 2 && list[0] == "chicken" && list[1] == "tomato"),
                5,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(expected));

        var sut = new RecipeService(adapterMock.Object, new SearchRecipesByIngredientsQueryDtoValidator());

        var result = await sut.SearchByIngredientsAsync(new SearchRecipesByIngredientsQueryDto(" chicken , tomato , CHICKEN ", 5));

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("Chicken Salad", result.Value[0].Title);
    }

    [Theory]
    [InlineData("", 10, "Ingredients")]
    [InlineData(" , , ", 10, "Ingredients")]
    [InlineData("chicken", 0, "Limit")]
    [InlineData("chicken", 21, "Limit")]
    public async Task RecipeService_WithInvalidQuery_ReturnsValidationFailure(string ingredients, int limit, string expectedCode)
    {
        var adapterMock = new Mock<IFoodExternalAdapter>();
        var sut = new RecipeService(adapterMock.Object, new SearchRecipesByIngredientsQueryDtoValidator());

        var result = await sut.SearchByIngredientsAsync(new SearchRecipesByIngredientsQueryDto(ingredients, limit));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(expectedCode, result.Error.Code);
        adapterMock.Verify(
            a => a.SearchRecipesByIngredientsAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RecipesController_WhenServiceUnavailable_Returns503()
    {
        var serviceMock = new Mock<IRecipeService>();
        serviceMock
            .Setup(s => s.SearchByIngredientsAsync(It.IsAny<SearchRecipesByIngredientsQueryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyList<RecipeDto>>(
                Error.ServiceUnavailable("ExternalApiUnavailable", "Unavailable")));

        var controller = new RecipesController(serviceMock.Object);

        var actionResult = await controller.SearchByIngredients("chicken,rice", 10, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, objectResult.StatusCode);
    }
}
