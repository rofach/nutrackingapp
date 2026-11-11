using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Interfaces;
using Xunit;

namespace NutritionTrackingApp.Tests;

public class ProductServiceTests
{
    private class FakeProductRepository : IProductRepository
    {
        private readonly List<Product> _products = new();

        public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_products.FirstOrDefault(p => p.Id == id));
        }

        public Task<IReadOnlyList<Product>> GetAllAsync(string? searchTerm = null, CancellationToken cancellationToken = default)
        {
            var result = _products.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(searchTerm))
                result = result.Where(p => p.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));

            return Task.FromResult<IReadOnlyList<Product>>(result.ToList());
        }

        public Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
        {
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
        // Arrange
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);
        var dto = new CreateProductDto("Banana", "Fruit", 89, 1.1, 0.3, 22.8);

        // Act
        var result = await sut.CreateProductAsync(dto);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Banana", result.Value.Name);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
    }

    [Fact]
    public async Task CreateProduct_WithEmptyName_ReturnsValidationFailureViaFluentValidation()
    {
        // Arrange
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);
        var dto = new CreateProductDto("  ", "Fruit", 89, 1.1, 0.3, 22.8);

        // Act
        var result = await sut.CreateProductAsync(dto);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Name", result.Error.Code);
        Assert.Equal("Product name is required.", result.Error.Message);
    }

    [Fact]
    public async Task CreateProduct_WithNegativeCalories_ReturnsValidationFailureViaFluentValidation()
    {
        // Arrange
        var repo = new FakeProductRepository();
        var validator = new CreateProductDtoValidator();
        var sut = new ProductService(repo, validator);
        var dto = new CreateProductDto("Apple", "Fruit", -10, 0.3, 0.2, 25);

        // Act
        var result = await sut.CreateProductAsync(dto);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Calories", result.Error.Code);
        Assert.Equal("Calories cannot be negative.", result.Error.Message);
    }
}
