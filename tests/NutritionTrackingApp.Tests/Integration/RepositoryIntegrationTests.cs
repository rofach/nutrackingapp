using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.Repositories;

namespace NutritionTrackingApp.Tests.Integration;

public class RepositoryIntegrationTests : IDisposable
{
    private readonly NutritionDbContext _context;
    private readonly ProductRepository _productRepository;
    private readonly FoodDiaryRepository _foodDiaryRepository;

    public RepositoryIntegrationTests()
    {
        var options = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new NutritionDbContext(options);
        _productRepository = new ProductRepository(_context);
        _foodDiaryRepository = new FoodDiaryRepository(_context);
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }

    [Fact]
    public async Task AddAsync_PersistsProductAndCanBeReadFromDatabase()
    {
        var product = new Product
        {
            Name = "Куряче філе",
            Category = "М'ясо",
            Calories = 165.0,
            ProteinGrams = 31.0,
            FatGrams = 3.6,
            CarbsGrams = 0.0
        };

        var created = await _productRepository.AddAsync(product);

        var savedInDb = await _context.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == created.Id);

        Assert.NotNull(savedInDb);
        Assert.Equal("Куряче філе", savedInDb.Name);
        Assert.Equal("М'ясо", savedInDb.Category);
        Assert.Equal(165.0, savedInDb.Calories);
        Assert.Equal(31.0, savedInDb.ProteinGrams);
        Assert.Equal(3.6, savedInDb.FatGrams);
        Assert.Equal(0.0, savedInDb.CarbsGrams);
    }

    [Fact]
    public async Task UpdateAsync_ModifiesProductFieldsAndPersistsChangesInDatabase()
    {
        var product = new Product
        {
            Name = "Сир кисломолочний 5%",
            Category = "Молочні продукти",
            Calories = 121.0,
            ProteinGrams = 17.0,
            FatGrams = 5.0,
            CarbsGrams = 1.8
        };
        await _productRepository.AddAsync(product);

        product.Name = "Сир кисломолочний 9%";
        product.Calories = 157.0;
        product.FatGrams = 9.0;

        await _productRepository.UpdateAsync(product);

        var updatedInDb = await _context.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == product.Id);

        Assert.NotNull(updatedInDb);
        Assert.Equal("Сир кисломолочний 9%", updatedInDb.Name);
        Assert.Equal(157.0, updatedInDb.Calories);
        Assert.Equal(9.0, updatedInDb.FatGrams);
        Assert.NotNull(updatedInDb.UpdatedAt);
    }

    [Fact]
    public async Task DeleteAsync_RemovesEntitySoItIsNoLongerInDatabase()
    {
        var entry = new FoodDiaryEntry
        {
            ProductId = Guid.NewGuid(),
            ProductName = "Вівсянка",
            Date = new DateOnly(2026, 11, 25),
            MealType = MealType.Breakfast,
            WeightGrams = 100.0,
            Calories = 389.0,
            ProteinGrams = 16.9,
            FatGrams = 6.9,
            CarbsGrams = 66.3
        };
        await _foodDiaryRepository.AddAsync(entry);

        await _foodDiaryRepository.DeleteAsync(entry);

        var deletedInDb = await _context.FoodDiaryEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == entry.Id);

        Assert.Null(deletedInDb);
    }

    [Fact]
    public async Task GetAllAsync_WithSearchTerm_FiltersCaseInsensitivelyAndSortsAlphabetically()
    {
        await _productRepository.AddAsync(new Product { Name = "Яблуко Голден", Calories = 52 });
        await _productRepository.AddAsync(new Product { Name = "Куряче філе", Calories = 165 });
        await _productRepository.AddAsync(new Product { Name = "Яблуко Зелене", Calories = 48 });
        await _productRepository.AddAsync(new Product { Name = "Яблучний сік", Calories = 46 });

        var filtered = await _productRepository.GetAllAsync("ЯБЛУК");

        Assert.Equal(2, filtered.Count);
        Assert.Equal("Яблуко Голден", filtered[0].Name);
        Assert.Equal("Яблуко Зелене", filtered[1].Name);
    }

    [Fact]
    public async Task GetByDateRangeAsync_FiltersEntriesByPeriodAndSortsByDateThenMealType()
    {
        var userId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        await _foodDiaryRepository.AddAsync(new FoodDiaryEntry
        {
            UserId = userId,
            ProductId = productId,
            ProductName = "Гречка",
            Date = new DateOnly(2026, 11, 22),
            MealType = MealType.Dinner,
            WeightGrams = 150,
            Calories = 165
        });
        await _foodDiaryRepository.AddAsync(new FoodDiaryEntry
        {
            UserId = userId,
            ProductId = productId,
            ProductName = "Омлет",
            Date = new DateOnly(2026, 11, 21),
            MealType = MealType.Breakfast,
            WeightGrams = 120,
            Calories = 180
        });
        await _foodDiaryRepository.AddAsync(new FoodDiaryEntry
        {
            UserId = userId,
            ProductId = productId,
            ProductName = "Куряче філе",
            Date = new DateOnly(2026, 11, 22),
            MealType = MealType.Lunch,
            WeightGrams = 200,
            Calories = 330
        });
        await _foodDiaryRepository.AddAsync(new FoodDiaryEntry
        {
            UserId = userId,
            ProductId = productId,
            ProductName = "Сир",
            Date = new DateOnly(2026, 11, 25),
            MealType = MealType.Snack,
            WeightGrams = 100,
            Calories = 121
        });

        var entries = await _foodDiaryRepository.GetByDateRangeAsync(
            new DateOnly(2026, 11, 21),
            new DateOnly(2026, 11, 23),
            userId);

        Assert.Equal(3, entries.Count);
        Assert.Equal("Омлет", entries[0].ProductName);
        Assert.Equal("Куряче філе", entries[1].ProductName);
        Assert.Equal("Гречка", entries[2].ProductName);
    }

    [Fact]
    public async Task GetByDateRangeAsync_StrictlyIsolatesEntriesByUserIdOnSameDate()
    {
        var userAId = Guid.NewGuid();
        var userBId = Guid.NewGuid();
        var date = new DateOnly(2026, 11, 21);
        var productId = Guid.NewGuid();

        await _foodDiaryRepository.AddAsync(new FoodDiaryEntry
        {
            UserId = userAId,
            ProductId = productId,
            ProductName = "Вівсянка користувача A",
            Date = date,
            MealType = MealType.Breakfast,
            WeightGrams = 100,
            Calories = 350
        });
        await _foodDiaryRepository.AddAsync(new FoodDiaryEntry
        {
            UserId = userBId,
            ProductId = productId,
            ProductName = "Піца користувача B",
            Date = date,
            MealType = MealType.Breakfast,
            WeightGrams = 250,
            Calories = 650
        });

        var userAEntries = await _foodDiaryRepository.GetByDateRangeAsync(date, date, userAId);
        var userBEntries = await _foodDiaryRepository.GetByDateRangeAsync(date, date, userBId);

        var entryA = Assert.Single(userAEntries);
        Assert.Equal(userAId, entryA.UserId);
        Assert.Equal("Вівсянка користувача A", entryA.ProductName);

        var entryB = Assert.Single(userBEntries);
        Assert.Equal(userBId, entryB.UserId);
        Assert.Equal("Піца користувача B", entryB.ProductName);
    }

    [Fact]
    public async Task ProductRepository_GetByExternalIdAndDelete_WorksAsExpected()
    {
        Assert.Null(await _productRepository.GetByExternalIdAsync("   "));

        var product = new Product
        {
            Name = "External Oat",
            ExternalId = "OFF:ABC123",
            Calories = 380
        };
        await _productRepository.AddAsync(product);

        var found = await _productRepository.GetByExternalIdAsync(" off:abc123 ");
        Assert.NotNull(found);
        Assert.Equal(product.Id, found.Id);

        await _productRepository.DeleteAsync(product);
        Assert.Null(await _productRepository.GetByIdAsync(product.Id));
    }

    [Fact]
    public async Task FoodDiaryRepository_UpdateAsync_ModifiesEntryAndSetsUpdatedAt()
    {
        var entry = new FoodDiaryEntry
        {
            ProductId = Guid.NewGuid(),
            ProductName = "Омлет",
            Date = new DateOnly(2026, 11, 26),
            MealType = MealType.Breakfast,
            WeightGrams = 100,
            Calories = 150
        };
        await _foodDiaryRepository.AddAsync(entry);

        entry.WeightGrams = 200;
        entry.Calories = 300;
        await _foodDiaryRepository.UpdateAsync(entry);

        var updated = await _foodDiaryRepository.GetByIdAsync(entry.Id);
        Assert.NotNull(updated);
        Assert.Equal(200, updated.WeightGrams);
        Assert.Equal(300, updated.Calories);
        Assert.NotNull(updated.UpdatedAt);
    }
}
