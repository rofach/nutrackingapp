using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Infrastructure;
using NutritionTrackingApp.Infrastructure.Data;

namespace NutritionTrackingApp.Tests.Infrastructure;

public class PersistenceConfigurationTests
{
    [Fact]
    public void AddInfrastructureServices_WithConnectionString_RegistersSqlServerProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=(localdb)\\mssqllocaldb;Database=NutritionTrackingTestDb;Trusted_Connection=True;"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddInfrastructureServices(configuration);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<NutritionDbContext>();

        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", dbContext.Database.ProviderName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddInfrastructureServices_WithoutConnectionString_ThrowsInvalidOperationException(string? connectionString)
    {
        var values = new Dictionary<string, string?>();
        if (connectionString is not null)
        {
            values["ConnectionStrings:DefaultConnection"] = connectionString;
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() => services.AddInfrastructureServices(configuration));
    }

    [Fact]
    public void NutritionDbContext_AppliesEntityTypeConfigurationsAndIndexes()
    {
        var options = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new NutritionDbContext(options);

        var productType = context.Model.FindEntityType(typeof(Product));
        Assert.NotNull(productType);
        Assert.Equal(200, productType.FindProperty(nameof(Product.Name))!.GetMaxLength());
        Assert.False(productType.FindProperty(nameof(Product.Name))!.IsNullable);
        Assert.Equal(100, productType.FindProperty(nameof(Product.Category))!.GetMaxLength());
        Assert.Equal(200, productType.FindProperty(nameof(Product.ExternalId))!.GetMaxLength());
        Assert.Equal(32, productType.FindProperty(nameof(Product.Source))!.GetMaxLength());

        var productIndexes = productType.GetIndexes().ToList();
        Assert.Contains(productIndexes, i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Product.Name)]));
        var externalIdIndex = Assert.Single(
            productIndexes,
            i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Product.ExternalId)]));
        Assert.True(externalIdIndex.IsUnique);

        var micronutrientsNav = productType.FindNavigation(nameof(Product.Micronutrients));
        Assert.NotNull(micronutrientsNav);
        Assert.True(micronutrientsNav.TargetEntityType.IsOwned());

        var diaryType = context.Model.FindEntityType(typeof(FoodDiaryEntry));
        Assert.NotNull(diaryType);
        Assert.Equal(200, diaryType.FindProperty(nameof(FoodDiaryEntry.ProductName))!.GetMaxLength());
        Assert.False(diaryType.FindProperty(nameof(FoodDiaryEntry.ProductName))!.IsNullable);
        Assert.Equal(20, diaryType.FindProperty(nameof(FoodDiaryEntry.MealType))!.GetMaxLength());

        var diaryIndexes = diaryType.GetIndexes().ToList();
        Assert.Contains(diaryIndexes, i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(FoodDiaryEntry.Date)]));
        Assert.Contains(diaryIndexes, i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(FoodDiaryEntry.Date), nameof(FoodDiaryEntry.MealType)]));
        Assert.Contains(diaryIndexes, i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(FoodDiaryEntry.ProductId)]));
    }

    [Fact]
    public async Task DataSeeder_SeedAsync_IsIdempotentAcrossRestarts()
    {
        var dbName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        await using (var firstContext = new NutritionDbContext(options))
        {
            await DataSeeder.SeedAsync(firstContext);
            Assert.Equal(3, await firstContext.Products.CountAsync());
        }

        await using (var secondContext = new NutritionDbContext(options))
        {
            await DataSeeder.SeedAsync(secondContext);
            Assert.Equal(3, await secondContext.Products.CountAsync());
        }
    }
}
