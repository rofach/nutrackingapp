using Moq;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Tests.Products;

public class ProductServiceTests
{
    private readonly Mock<IProductRepository> _repositoryMock = new();
    private readonly ProductService _sut;

    public ProductServiceTests()
    {
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product p, CancellationToken _) => p);

        _sut = new ProductService(_repositoryMock.Object, new CreateProductDtoValidator());
    }

    [Fact]
    public async Task CreateProduct_WithValidData_ReturnsSuccessAndPersistsOnce()
    {
        var dto = new CreateProductDto("Banana", "Fruit", 89, 1.1, 0.3, 22.8);

        var result = await _sut.CreateProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal("Banana", result.Value.Name);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        _repositoryMock.Verify(
            r => r.AddAsync(It.Is<Product>(p => p.Name == "Banana" && p.Calories == 89), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateProduct_TrimsName()
    {
        var dto = new CreateProductDto("  Banana  ", "Fruit", 89, 1.1, 0.3, 22.8);

        var result = await _sut.CreateProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal("Banana", result.Value.Name);
    }

    [Fact]
    public async Task CreateProduct_WithBoundaryValues_Succeeds()
    {
        var dto = new CreateProductDto(new string('a', 200), "Category", 0, 0, 0, 0);

        var result = await _sut.CreateProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(200, result.Value.Name.Length);
        Assert.Equal(0, result.Value.Calories);
    }

    [Theory]
    [InlineData("", "Product name is required.")]
    [InlineData("   ", "Product name is required.")]
    public async Task CreateProduct_WithEmptyName_ReturnsValidationFailure(string name, string expectedMessage)
    {
        var dto = new CreateProductDto(name, "Fruit", 89, 1.1, 0.3, 22.8);

        var result = await _sut.CreateProductAsync(dto);

        AssertValidationFailure(result, "Name", expectedMessage);
    }

    [Fact]
    public async Task CreateProduct_WithNameExceeding200Chars_ReturnsValidationFailure()
    {
        var dto = new CreateProductDto(new string('a', 201), "Category", 100, 10, 5, 20);

        var result = await _sut.CreateProductAsync(dto);

        AssertValidationFailure(result, "Name", "Product name cannot exceed 200 characters.");
    }

    [Fact]
    public async Task CreateProduct_WithNullCategory_Succeeds()
    {
        var dto = new CreateProductDto("Banana", null, 89, 1.1, 0.3, 22.8);

        var result = await _sut.CreateProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Category);
    }

    [Fact]
    public async Task CreateProduct_WithCategoryOf100Chars_Succeeds()
    {
        var category = new string('c', 100);
        var dto = new CreateProductDto("Banana", category, 89, 1.1, 0.3, 22.8);

        var result = await _sut.CreateProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(100, result.Value.Category?.Length);
    }

    [Fact]
    public async Task CreateProduct_WithCategoryExceeding100Chars_ReturnsValidationFailure()
    {
        var dto = new CreateProductDto("Banana", new string('c', 101), 89, 1.1, 0.3, 22.8);

        var result = await _sut.CreateProductAsync(dto);

        AssertValidationFailure(result, "Category", "Category cannot exceed 100 characters.");
    }

    [Theory]
    [InlineData(-10, 1, 1, 1, "Calories", "Calories cannot be negative.")]
    [InlineData(100, -1, 1, 1, "ProteinGrams", "Protein cannot be negative.")]
    [InlineData(100, 1, -1, 1, "FatGrams", "Fat cannot be negative.")]
    [InlineData(100, 1, 1, -1, "CarbsGrams", "Carbohydrates cannot be negative.")]
    public async Task CreateProduct_WithNegativeNutrient_ReturnsValidationFailure(
        double calories, double protein, double fat, double carbs, string expectedCode, string expectedMessage)
    {
        var dto = new CreateProductDto("Egg", "Poultry", calories, protein, fat, carbs);

        var result = await _sut.CreateProductAsync(dto);

        AssertValidationFailure(result, expectedCode, expectedMessage);
    }

    [Fact]
    public async Task CreateProduct_WithNullDto_ReturnsValidationFailure()
    {
        var result = await _sut.CreateProductAsync(null!);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetProductById_WithExistingId_ReturnsProductDto()
    {
        var product = CreateProduct("Oatmeal", 389);
        _repositoryMock
            .Setup(r => r.GetByIdAsync(product.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(product);

        var result = await _sut.GetProductByIdAsync(product.Id.ToString());

        Assert.True(result.IsSuccess);
        Assert.Equal(product.Id, result.Value.Id);
        Assert.Equal("Oatmeal", result.Value.Name);
        Assert.Equal(389, result.Value.Calories);
    }

    [Fact]
    public async Task GetProductById_WithNonExistentId_ReturnsProductNotFound()
    {
        _repositoryMock
            .Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product?)null);

        var result = await _sut.GetProductByIdAsync(Guid.NewGuid());

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("ProductNotFound", result.Error.Code);
    }

    [Theory]
    [InlineData("non-existent-guid")]
    [InlineData("12345")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetProductById_WithInvalidIdFormat_ReturnsProductNotFoundWithoutQueryingRepository(string invalidId)
    {
        var result = await _sut.GetProductByIdAsync(invalidId);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("ProductNotFound", result.Error.Code);
        _repositoryMock.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("chicken")]
    [InlineData("CHICKEN")]
    public async Task GetProducts_PassesSearchTermToRepository(string? searchTerm)
    {
        _repositoryMock
            .Setup(r => r.GetAllAsync(searchTerm, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { CreateProduct("Chicken Breast", 165) });

        var result = await _sut.GetProductsAsync(searchTerm);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("Chicken Breast", result.Value[0].Name);
        _repositoryMock.Verify(r => r.GetAllAsync(searchTerm, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetProducts_WhenRepositoryReturnsNothing_ReturnsEmptyList()
    {
        _repositoryMock
            .Setup(r => r.GetAllAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        var result = await _sut.GetProductsAsync("non-existent-product");

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    private void AssertValidationFailure(Result<ProductDto> result, string expectedCode, string expectedMessage)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(expectedCode, result.Error.Code);
        Assert.Equal(expectedMessage, result.Error.Message);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Product CreateProduct(string name, double calories) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Calories = calories
    };
}
