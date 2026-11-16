using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.Repositories;
using Xunit;

namespace NutritionTrackingApp.Tests.Products;

public class ProductRepositoryTests
{
    private static NutritionDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new NutritionDbContext(options);
    }

    [Fact]
    public async Task GetAllAsync_WithSearchTerm_ReturnsCaseInsensitiveFilteredResults()
    {
        using var context = CreateInMemoryDbContext();
        context.Products.AddRange(
            new Product { Name = "Куряче філе", Calories = 165, Category = "Meat" },
            new Product { Name = "Гречка", Calories = 343, Category = "Grains" },
            new Product { Name = "Яблуко", Calories = 52, Category = "Fruits" }
        );
        await context.SaveChangesAsync();

        var repository = new ProductRepository(context);

        var results = await repository.GetAllAsync("КУР");

        Assert.Single(results);
        Assert.Equal("Куряче філе", results[0].Name);
    }

    [Fact]
    public async Task GetAllAsync_WithoutSearchTerm_ReturnsAllOrderedByName()
    {
        using var context = CreateInMemoryDbContext();
        context.Products.AddRange(
            new Product { Name = "Яблуко", Calories = 52 },
            new Product { Name = "Банан", Calories = 89 },
            new Product { Name = "Апельсин", Calories = 47 }
        );
        await context.SaveChangesAsync();

        var repository = new ProductRepository(context);

        var results = await repository.GetAllAsync();

        Assert.Equal(3, results.Count);
        Assert.Equal("Апельсин", results[0].Name);
        Assert.Equal("Банан", results[1].Name);
        Assert.Equal("Яблуко", results[2].Name);
    }

    [Fact]
    public async Task GetByIdAsync_WhenExists_ReturnsProduct()
    {
        using var context = CreateInMemoryDbContext();
        var product = new Product { Name = "Вівсянка", Calories = 389 };
        await context.Products.AddAsync(product);
        await context.SaveChangesAsync();

        var repository = new ProductRepository(context);

        var result = await repository.GetByIdAsync(product.Id);

        Assert.NotNull(result);
        Assert.Equal("Вівсянка", result.Name);
    }

    [Fact]
    public async Task GetByIdAsync_WhenDoesNotExist_ReturnsNull()
    {
        using var context = CreateInMemoryDbContext();
        var repository = new ProductRepository(context);

        var result = await repository.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }
}
