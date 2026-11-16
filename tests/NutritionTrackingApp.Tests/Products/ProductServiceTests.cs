using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Interfaces;
using Xunit;

namespace NutritionTrackingApp.Tests.Products;

public class ProductServiceTests
{
    private class FakeProductRepository : IProductRepository
    {
        private readonly List<Product> _products = new();

        public FakeProductRepository(IEnumerable<Product>? initialProducts = null)
        {
            if (initialProducts != null)
            {
                _products.AddRange(initialProducts);
            }
        }

        public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_products.FirstOrDefault(p => p.Id == id));
        }

        public Task<IReadOnlyList<Product>> GetAllAsync(string? searchTerm = null, CancellationToken cancellationToken = default)
        {
            var result = _products.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                result = result.Where(p => p.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            return Task.FromResult<IReadOnlyList<Product>>(result.OrderBy(p => p.Name).ToList());
        }

        public Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
        {
            if (product.Id == Guid.Empty)
            {
                product.Id = Guid.NewGuid();
            }
            _products.Add(product);
            return Task.FromResult(product);
        }

        public Task DeleteAsync(Product product, CancellationToken cancellationToken = default)
        {
            _products.Remove(product);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task CreateProduct_WithValidData_ReturnsSuccessResult()
    {
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);
        var dto = new CreateProductDto("Banana", "Fruit", 89, 1.1, 0.3, 22.8);

        var result = await sut.CreateProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal("Banana", result.Value.Name);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
    }

    [Fact]
    public async Task CreateProduct_WithEmptyName_ReturnsValidationFailureViaFluentValidation()
    {
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);
        var dto = new CreateProductDto("  ", "Fruit", 89, 1.1, 0.3, 22.8);

        var result = await sut.CreateProductAsync(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Name", result.Error.Code);
        Assert.Equal("Product name is required.", result.Error.Message);
    }

    [Fact]
    public async Task CreateProduct_WithNegativeCalories_ReturnsValidationFailureViaFluentValidation()
    {
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);
        var dto = new CreateProductDto("Apple", "Fruit", -10, 0.3, 0.2, 25);

        var result = await sut.CreateProductAsync(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Calories", result.Error.Code);
        Assert.Equal("Calories cannot be negative.", result.Error.Message);
    }

    [Fact]
    public async Task CreateProduct_WithNegativeNutrients_ReturnsValidationFailure()
    {
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);

        var negativeProteinResult = await sut.CreateProductAsync(new CreateProductDto("Egg", "Poultry", 100, -1, 5, 1));
        var negativeFatResult = await sut.CreateProductAsync(new CreateProductDto("Egg", "Poultry", 100, 10, -5, 1));
        var negativeCarbsResult = await sut.CreateProductAsync(new CreateProductDto("Egg", "Poultry", 100, 10, 5, -2));

        Assert.True(negativeProteinResult.IsFailure);
        Assert.Equal("ProteinGrams", negativeProteinResult.Error.Code);

        Assert.True(negativeFatResult.IsFailure);
        Assert.Equal("FatGrams", negativeFatResult.Error.Code);

        Assert.True(negativeCarbsResult.IsFailure);
        Assert.Equal("CarbsGrams", negativeCarbsResult.Error.Code);
    }

    [Fact]
    public async Task CreateProduct_WithBoundaryValues_Succeeds()
    {
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);
        var name200 = new string('a', 200);
        var dto = new CreateProductDto(name200, "Category", 0, 0, 0, 0);

        var result = await sut.CreateProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(200, result.Value.Name.Length);
        Assert.Equal(0, result.Value.Calories);
    }

    [Fact]
    public async Task CreateProduct_WithNameExceeding200Chars_ReturnsValidationFailure()
    {
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);
        var name201 = new string('a', 201);
        var dto = new CreateProductDto(name201, "Category", 100, 10, 5, 20);

        var result = await sut.CreateProductAsync(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Name", result.Error.Code);
    }

    [Fact]
    public async Task CreateProduct_WithNullDto_ReturnsValidationFailure()
    {
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);

        var result = await sut.CreateProductAsync(null!);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task GetProductByIdAsync_WithExistingId_ReturnsProductDto()
    {
        var productId = Guid.NewGuid();
        var existingProduct = new Product
        {
            Id = productId,
            Name = "Oatmeal",
            Category = "Grains",
            Calories = 389,
            ProteinGrams = 16.9,
            FatGrams = 6.9,
            CarbsGrams = 66.3
        };
        var repo = new FakeProductRepository(new[] { existingProduct });
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);

        var resultGuid = await sut.GetProductByIdAsync(productId);
        var resultString = await sut.GetProductByIdAsync(productId.ToString());

        Assert.True(resultGuid.IsSuccess);
        Assert.Equal(productId, resultGuid.Value.Id);
        Assert.Equal("Oatmeal", resultGuid.Value.Name);
        Assert.Equal(389, resultGuid.Value.Calories);

        Assert.True(resultString.IsSuccess);
        Assert.Equal(productId, resultString.Value.Id);
    }

    [Fact]
    public async Task GetProductByIdAsync_WithNonExistentId_ReturnsProductNotFound()
    {
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);
        var unknownId = Guid.NewGuid();

        var result = await sut.GetProductByIdAsync(unknownId);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("ProductNotFound", result.Error.Code);
    }

    [Theory]
    [InlineData("non-existent-guid")]
    [InlineData("12345")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetProductByIdAsync_WithInvalidStringId_ReturnsProductNotFound(string invalidId)
    {
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);

        var result = await sut.GetProductByIdAsync(invalidId);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("ProductNotFound", result.Error.Code);
    }

    [Fact]
    public async Task GetProductsAsync_WithoutSearchTerm_ReturnsAllProducts()
    {
        var p1 = new Product { Id = Guid.NewGuid(), Name = "Chicken Breast", Calories = 165 };
        var p2 = new Product { Id = Guid.NewGuid(), Name = "Greek Yogurt", Calories = 59 };
        var repo = new FakeProductRepository(new[] { p1, p2 });
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);

        var result = await sut.GetProductsAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
    }

    [Theory]
    [InlineData("chicken")]
    [InlineData("CHICKEN")]
    [InlineData("Breast")]
    [InlineData("  chicken  ")]
    public async Task GetProductsAsync_WithSearchTerm_ReturnsCaseInsensitiveMatches(string searchTerm)
    {
        var p1 = new Product { Id = Guid.NewGuid(), Name = "Chicken Breast", Calories = 165 };
        var p2 = new Product { Id = Guid.NewGuid(), Name = "Greek Yogurt", Calories = 59 };
        var repo = new FakeProductRepository(new[] { p1, p2 });
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);

        var result = await sut.GetProductsAsync(searchTerm);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("Chicken Breast", result.Value[0].Name);
    }

    [Fact]
    public async Task GetProductsAsync_WithNonMatchingSearchTerm_ReturnsEmptyList()
    {
        var p1 = new Product { Id = Guid.NewGuid(), Name = "Chicken Breast", Calories = 165 };
        var repo = new FakeProductRepository(new[] { p1 });
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);

        var result = await sut.GetProductsAsync("non-existent-product");

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }
}
