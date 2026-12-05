using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.Products;

public class ProductsControllerTests
{
    private readonly Mock<IProductService> _serviceMock = new();
    private readonly ProductsController _sut;

    public ProductsControllerTests()
    {
        _sut = new ProductsController(_serviceMock.Object);
    }

    [Fact]
    public async Task GetProductById_WhenProductExists_Returns200OkWithProductData()
    {
        var dto = CreateProductDto("Chicken Breast", 165);
        _serviceMock
            .Setup(s => s.GetProductByIdAsync(dto.Id.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(dto));

        var actionResult = await _sut.GetProductById(dto.Id.ToString(), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal(dto, okResult.Value);
    }

    [Fact]
    public async Task GetProductById_WhenProductDoesNotExist_Returns404NotFoundWithProductNotFoundCode()
    {
        var id = Guid.NewGuid().ToString();
        _serviceMock
            .Setup(s => s.GetProductByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ProductDto>(Error.NotFound("ProductNotFound", "Product was not found.")));

        var actionResult = await _sut.GetProductById(id, CancellationToken.None);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status404NotFound, notFoundResult.StatusCode);
        Assert.Equal("ProductNotFound", GetErrorCode(notFoundResult));
    }

    [Fact]
    public async Task CreateProduct_WithValidData_Returns201CreatedAtGetProductById()
    {
        var request = new CreateProductDto("Banana", "Fruit", 89, 1.1, 0.3, 22.8);
        var created = new ProductDto(Guid.NewGuid(), "Banana", "Fruit", 89, 1.1, 0.3, 22.8);
        _serviceMock
            .Setup(s => s.CreateProductAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(created));

        var actionResult = await _sut.CreateProduct(request, CancellationToken.None);

        var createdResult = Assert.IsType<CreatedAtActionResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status201Created, createdResult.StatusCode);
        Assert.Equal(nameof(ProductsController.GetProductById), createdResult.ActionName);
        Assert.Equal(created.Id, createdResult.RouteValues?["id"]);
        Assert.Equal(created, createdResult.Value);
    }

    [Theory]
    [InlineData("Name", "Product name is required.")]
    [InlineData("Calories", "Calories cannot be negative.")]
    public async Task CreateProduct_WhenValidationFails_Returns400BadRequest(string code, string message)
    {
        var request = new CreateProductDto("", "Category", -50, 10, 5, 10);
        _serviceMock
            .Setup(s => s.CreateProductAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ProductDto>(Error.Validation(code, message)));

        var actionResult = await _sut.CreateProduct(request, CancellationToken.None);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequestResult.StatusCode);
        Assert.Equal(code, GetErrorCode(badRequestResult));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("chicken")]
    public async Task GetProducts_DelegatesSearchTermAndReturns200Ok(string? searchTerm)
    {
        IReadOnlyList<ProductDto> products = new List<ProductDto> { CreateProductDto("Chicken Breast", 165) };
        _serviceMock
            .Setup(s => s.GetProductsAsync(searchTerm, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(products));

        var actionResult = await _sut.GetProducts(searchTerm, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Same(products, okResult.Value);
        _serviceMock.Verify(s => s.GetProductsAsync(searchTerm, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetProducts_WithExcludeRestrictedTrue_DelegatesToFilteredOverload()
    {
        IReadOnlyList<ProductDto> products = new List<ProductDto> { CreateProductDto("Apple", 52) };
        _serviceMock
            .Setup(s => s.GetProductsAsync("apple", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(products));

        var actionResult = await _sut.GetProducts("apple", CancellationToken.None, excludeRestricted: true);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Same(products, okResult.Value);
        _serviceMock.Verify(s => s.GetProductsAsync("apple", true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SearchProducts_WithValidQuery_Returns200Ok()
    {
        IReadOnlyList<ProductDto> products = new List<ProductDto> { CreateProductDto("Oatmeal", 389) };
        _serviceMock
            .Setup(s => s.SearchProductsAggregatedAsync(
                It.Is<SearchProductsQueryDto>(q => q.Query == "oat" && q.ExcludeRestricted),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(products));

        var actionResult = await _sut.SearchProducts("oat", CancellationToken.None, excludeRestricted: true);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Same(products, okResult.Value);
    }

    [Fact]
    public async Task SearchProducts_WhenExternalApiUnavailable_Returns503ServiceUnavailable()
    {
        _serviceMock
            .Setup(s => s.SearchProductsAggregatedAsync(It.IsAny<SearchProductsQueryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyList<ProductDto>>(
                Error.ServiceUnavailable("ExternalApiUnavailable", "Upstream error")));

        var actionResult = await _sut.SearchProducts(null, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, objectResult.StatusCode);
        Assert.Equal("ExternalApiUnavailable", GetErrorCode(objectResult));
    }

    [Fact]
    public async Task ImportExternalProduct_WhenNewProductImported_Returns201CreatedAtGetProductById()
    {
        var request = new ImportExternalProductDto("off:123", ProductSource.OpenFoodFacts, "Apple", "Fruit", 52, 0.3, 0.2, 14);
        var imported = CreateProductDto("Apple", 52);
        _serviceMock
            .Setup(s => s.ImportExternalProductAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ImportProductResult(imported, Created: true)));

        var actionResult = await _sut.ImportExternalProduct(request, CancellationToken.None);

        var createdResult = Assert.IsType<CreatedAtActionResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status201Created, createdResult.StatusCode);
        Assert.Equal(nameof(ProductsController.GetProductById), createdResult.ActionName);
        Assert.Equal(imported.Id, createdResult.RouteValues?["id"]);
        Assert.Equal(imported, createdResult.Value);
    }

    [Fact]
    public async Task ImportExternalProduct_WhenProductAlreadyExists_Returns200Ok()
    {
        var request = new ImportExternalProductDto("off:123", ProductSource.OpenFoodFacts, "Apple", "Fruit", 52, 0.3, 0.2, 14);
        var existing = CreateProductDto("Apple", 52);
        _serviceMock
            .Setup(s => s.ImportExternalProductAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ImportProductResult(existing, Created: false)));

        var actionResult = await _sut.ImportExternalProduct(request, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal(existing, okResult.Value);
    }

    [Fact]
    public async Task ImportExternalProduct_WhenValidationFails_Returns400BadRequest()
    {
        var request = new ImportExternalProductDto("", ProductSource.OpenFoodFacts, "", null, -1, 0, 0, 0);
        _serviceMock
            .Setup(s => s.ImportExternalProductAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ImportProductResult>(Error.Validation("ExternalId", "External ID is required.")));

        var actionResult = await _sut.ImportExternalProduct(request, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }

    private static string? GetErrorCode(ObjectResult result) =>
        result.Value?.GetType().GetProperty("code")?.GetValue(result.Value)?.ToString();

    private static ProductDto CreateProductDto(string name, double calories) =>
        new(Guid.NewGuid(), name, null, calories, 0, 0, 0);
}
