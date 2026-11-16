using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Interfaces;
using Xunit;

namespace NutritionTrackingApp.Tests.Products;

public class ProductsControllerTests
{
    private class FakeProductRepository : IProductRepository
    {
        private readonly List<Product> _products = new();

        public FakeProductRepository(IEnumerable<Product>? initial = null)
        {
            if (initial != null)
                _products.AddRange(initial);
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
                product.Id = Guid.NewGuid();
            _products.Add(product);
            return Task.FromResult(product);
        }

        public Task DeleteAsync(Product product, CancellationToken cancellationToken = default)
        {
            _products.Remove(product);
            return Task.CompletedTask;
        }
    }

    private static (ProductsController Controller, FakeProductRepository Repo) CreateController(IEnumerable<Product>? initial = null)
    {
        var repo = new FakeProductRepository(initial);
        var validator = new CreateProductDtoValidator();
        var service = new ProductService(repo, validator);
        var controller = new ProductsController(service);
        return (controller, repo);
    }

    [Fact]
    public async Task GetProductById_WhenProductExists_Returns200OkWithProductData()
    {
        var productId = Guid.NewGuid();
        var product = new Product
        {
            Id = productId,
            Name = "Chicken Breast",
            Category = "Meat",
            Calories = 165,
            ProteinGrams = 31,
            FatGrams = 3.6,
            CarbsGrams = 0
        };
        var (controller, _) = CreateController(new[] { product });

        var actionResult = await controller.GetProductById(productId.ToString(), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);

        var dto = Assert.IsType<ProductDto>(okResult.Value);
        Assert.Equal(productId, dto.Id);
        Assert.Equal("Chicken Breast", dto.Name);
        Assert.Equal(165, dto.Calories);
    }

    [Fact]
    public async Task GetProductById_WhenProductDoesNotExist_Returns404NotFoundWithProductNotFoundCode()
    {
        var (controller, _) = CreateController();
        var nonExistentId = Guid.NewGuid();

        var actionResult = await controller.GetProductById(nonExistentId.ToString(), CancellationToken.None);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status404NotFound, notFoundResult.StatusCode);

        var value = notFoundResult.Value;
        Assert.NotNull(value);
        var codeProp = value.GetType().GetProperty("code")?.GetValue(value)?.ToString();
        Assert.Equal("ProductNotFound", codeProp);
    }

    [Theory]
    [InlineData("non-existent-guid")]
    [InlineData("999999")]
    [InlineData("invalid-id")]
    public async Task GetProductById_WhenIdHasInvalidFormat_Returns404NotFoundWithProductNotFoundCode(string invalidId)
    {
        var (controller, _) = CreateController();

        var actionResult = await controller.GetProductById(invalidId, CancellationToken.None);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status404NotFound, notFoundResult.StatusCode);

        var value = notFoundResult.Value;
        Assert.NotNull(value);
        var codeProp = value.GetType().GetProperty("code")?.GetValue(value)?.ToString();
        Assert.Equal("ProductNotFound", codeProp);
    }

    [Fact]
    public async Task CreateProduct_WithEmptyName_Returns400BadRequest()
    {
        var (controller, _) = CreateController();
        var dto = new CreateProductDto("", "Category", 100, 10, 5, 10);

        var actionResult = await controller.CreateProduct(dto, CancellationToken.None);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequestResult.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_WithNegativeCalories_Returns400BadRequest()
    {
        var (controller, _) = CreateController();
        var dto = new CreateProductDto("Test Product", "Category", -50, 10, 5, 10);

        var actionResult = await controller.CreateProduct(dto, CancellationToken.None);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequestResult.StatusCode);

        var value = badRequestResult.Value;
        Assert.NotNull(value);
        var codeProp = value.GetType().GetProperty("code")?.GetValue(value)?.ToString();
        Assert.Equal("Calories", codeProp);
    }

    [Fact]
    public async Task CreateProduct_WithValidData_Returns201Created()
    {
        var (controller, _) = CreateController();
        var dto = new CreateProductDto("Banana", "Fruit", 89, 1.1, 0.3, 22.8);

        var actionResult = await controller.CreateProduct(dto, CancellationToken.None);

        var createdResult = Assert.IsType<CreatedAtActionResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status201Created, createdResult.StatusCode);
        Assert.Equal(nameof(ProductsController.GetProductById), createdResult.ActionName);

        var createdDto = Assert.IsType<ProductDto>(createdResult.Value);
        Assert.Equal("Banana", createdDto.Name);
        Assert.NotEqual(Guid.Empty, createdDto.Id);
    }

    [Fact]
    public async Task GetProducts_WithSearchTerm_ReturnsCaseInsensitiveMatches()
    {
        var products = new List<Product>
        {
            new() { Id = Guid.NewGuid(), Name = "Куряче філе", Calories = 165 },
            new() { Id = Guid.NewGuid(), Name = "Гречка", Calories = 343 }
        };
        var (controller, _) = CreateController(products);

        var actionResult = await controller.GetProducts("кур", CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        var list = Assert.IsAssignableFrom<IReadOnlyList<ProductDto>>(okResult.Value);

        Assert.Single(list);
        Assert.Equal("Куряче філе", list[0].Name);
    }

    [Fact]
    public async Task GetProducts_WithoutSearchTerm_ReturnsAllProducts()
    {
        var products = new List<Product>
        {
            new() { Id = Guid.NewGuid(), Name = "Куряче філе", Calories = 165 },
            new() { Id = Guid.NewGuid(), Name = "Гречка", Calories = 343 }
        };
        var (controller, _) = CreateController(products);

        var actionResult = await controller.GetProducts(null, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        var list = Assert.IsAssignableFrom<IReadOnlyList<ProductDto>>(okResult.Value);

        Assert.Equal(2, list.Count);
    }
}
