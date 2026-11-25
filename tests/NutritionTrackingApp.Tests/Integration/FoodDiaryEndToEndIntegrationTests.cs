using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Application.Services.FoodDiary;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.Repositories;

namespace NutritionTrackingApp.Tests.Integration;

public class FoodDiaryEndToEndIntegrationTests : IDisposable
{
    private readonly NutritionDbContext _context;
    private readonly ProductService _productService;
    private readonly FoodDiaryService _foodDiaryService;

    public FoodDiaryEndToEndIntegrationTests()
    {
        var options = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new NutritionDbContext(options);

        var productRepository = new ProductRepository(_context);
        var foodDiaryRepository = new FoodDiaryRepository(_context);

        var productValidator = new CreateProductDtoValidator();
        var foodDiaryEntryValidator = new CreateFoodDiaryEntryDtoValidator();

        _productService = new ProductService(productRepository, productValidator);
        _foodDiaryService = new FoodDiaryService(foodDiaryRepository, productRepository, foodDiaryEntryValidator);
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }

    [Fact]
    public async Task FullScenario_CreateProduct_LogMeal_VerifyScaledNutrientsInDb_DeleteEntry_VerifyRemovedFromDb()
    {
        var createProductDto = new CreateProductDto(
            Name: "Куряче філе",
            Category: "М'ясо",
            Calories: 165.0,
            ProteinGrams: 31.0,
            FatGrams: 3.6,
            CarbsGrams: 0.0
        );

        var productResult = await _productService.CreateProductAsync(createProductDto);
        Assert.True(productResult.IsSuccess);
        var productId = productResult.Value.Id;

        var productInDb = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
        Assert.NotNull(productInDb);
        Assert.Equal(165.0, productInDb.Calories);

        var logDate = new DateOnly(2026, 11, 25);
        var createEntryDto = new CreateFoodDiaryEntryDto(
            ProductId: productId,
            Date: logDate,
            MealType: MealType.Lunch,
            WeightGrams: 200.0
        );

        var entryResult = await _foodDiaryService.CreateEntryAsync(createEntryDto);
        Assert.True(entryResult.IsSuccess);
        var entryId = entryResult.Value.Id;

        Assert.Equal(330.0, entryResult.Value.Calories);
        Assert.Equal(62.0, entryResult.Value.ProteinGrams);
        Assert.Equal(7.2, entryResult.Value.FatGrams);
        Assert.Equal(0.0, entryResult.Value.CarbsGrams);

        var savedEntryInDb = await _context.FoodDiaryEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == entryId);

        Assert.NotNull(savedEntryInDb);
        Assert.Equal(productId, savedEntryInDb.ProductId);
        Assert.Equal("Куряче філе", savedEntryInDb.ProductName);
        Assert.Equal(logDate, savedEntryInDb.Date);
        Assert.Equal(MealType.Lunch, savedEntryInDb.MealType);
        Assert.Equal(200.0, savedEntryInDb.WeightGrams);
        Assert.Equal(330.0, savedEntryInDb.Calories);
        Assert.Equal(62.0, savedEntryInDb.ProteinGrams);
        Assert.Equal(7.2, savedEntryInDb.FatGrams);
        Assert.Equal(0.0, savedEntryInDb.CarbsGrams);

        var deleteResult = await _foodDiaryService.DeleteEntryAsync(entryId);
        Assert.True(deleteResult.IsSuccess);

        var deletedEntryInDb = await _context.FoodDiaryEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == entryId);

        Assert.Null(deletedEntryInDb);
    }
}
