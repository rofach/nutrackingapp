using Moq;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Products;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Application.Users;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Tests.Products;

public class ExternalProductSearchTests
{
    private readonly Mock<IProductRepository> _repositoryMock = new();
    private readonly Mock<IFoodExternalAdapter> _externalAdapterMock = new();

    public ExternalProductSearchTests()
    {
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product p, CancellationToken _) => p);
    }

    [Fact]
    public async Task SearchProductsAggregated_MergesLocalAndExternalWithoutDuplicates_AndCachesWhenEnabled()
    {
        var localOatmeal = new Product
        {
            Id = Guid.NewGuid(),
            Name = "Oatmeal",
            Calories = 389,
            ProteinGrams = 16.9,
            FatGrams = 6.9,
            CarbsGrams = 66.3,
            Source = ProductSource.Local
        };

        _repositoryMock
            .Setup(r => r.GetAllAsync("oat", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { localOatmeal });

        _repositoryMock
            .Setup(r => r.GetByExternalIdAsync("spoonacular:99", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product?)null);

        var externalProducts = new List<ExternalProductDto>
        {
            new("spoonacular:1", ProductSource.Spoonacular, "oatmeal", "Grains", 380, 15, 6, 65),
            new("spoonacular:99", ProductSource.Spoonacular, "Oat Milk", "Dairy Alternatives", 45, 1.0, 1.5, 6.7,
                new ProductMicronutrientsDto(VitaminDMcg: 1.5, CalciumMg: 120))
        };

        _externalAdapterMock
            .Setup(a => a.SearchProductsAsync("oat", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<ExternalProductDto>>(externalProducts));

        var sut = CreateService(enableLocalCaching: true);

        var result = await sut.SearchProductsAggregatedAsync(new SearchProductsQueryDto("oat"));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Oatmeal", result.Value[0].Name);
        Assert.Equal("Oat Milk", result.Value[1].Name);
        Assert.Equal(ProductSource.Spoonacular, result.Value[1].Source);
        Assert.Equal(1.5, result.Value[1].Micronutrients?.VitaminDMcg);
        Assert.Equal(120, result.Value[1].Micronutrients?.CalciumMg);
        _repositoryMock.Verify(
            r => r.AddAsync(It.Is<Product>(p => p.ExternalId == "spoonacular:99"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SearchProductsAggregated_WhenLocalCachingDisabled_DoesNotPersistExternalProducts()
    {
        _repositoryMock
            .Setup(r => r.GetAllAsync("yogurt", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        _externalAdapterMock
            .Setup(a => a.SearchProductsAsync("yogurt", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<ExternalProductDto>>(new List<ExternalProductDto>
            {
                new("openfoodfacts:12345", ProductSource.OpenFoodFacts, "Greek Yogurt", "Dairy", 59, 10, 0.4, 3.6)
            }));

        var sut = CreateService(enableLocalCaching: false);

        var result = await sut.SearchProductsAggregatedAsync(new SearchProductsQueryDto("yogurt"));

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal(Guid.Empty, result.Value[0].Id);
        Assert.Null(result.Value[0].Micronutrients);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SearchProductsAggregated_WhenExternalFailsAndLocalMatchesExist_ReturnsLocalProducts()
    {
        var localProduct = new Product { Id = Guid.NewGuid(), Name = "Chicken Breast", Calories = 165 };
        _repositoryMock
            .Setup(r => r.GetAllAsync("chicken", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { localProduct });

        _externalAdapterMock
            .Setup(a => a.SearchProductsAsync("chicken", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyList<ExternalProductDto>>(
                Error.ServiceUnavailable("ExternalApiTimeout", "Timed out.")));

        var sut = CreateService(enableLocalCaching: true);

        var result = await sut.SearchProductsAggregatedAsync(new SearchProductsQueryDto("chicken"));

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("Chicken Breast", result.Value[0].Name);
    }

    [Fact]
    public async Task SearchProductsAggregated_WhenExternalFailsAndLocalIsEmpty_ReturnsFailure()
    {
        _repositoryMock
            .Setup(r => r.GetAllAsync("rare", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        _externalAdapterMock
            .Setup(a => a.SearchProductsAsync("rare", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyList<ExternalProductDto>>(
                Error.ServiceUnavailable("ExternalApiUnavailable", "Down.")));

        var sut = CreateService(enableLocalCaching: true);

        var result = await sut.SearchProductsAggregatedAsync(new SearchProductsQueryDto("rare"));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.ServiceUnavailable, result.Error.Type);
        Assert.Equal("ExternalApiUnavailable", result.Error.Code);
    }

    [Fact]
    public async Task SearchProductsAggregated_WhenBothSourcesEmpty_ReturnsEmptyList()
    {
        _repositoryMock
            .Setup(r => r.GetAllAsync("unknown", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        _externalAdapterMock
            .Setup(a => a.SearchProductsAsync("unknown", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<ExternalProductDto>>(Array.Empty<ExternalProductDto>()));

        var sut = CreateService(enableLocalCaching: true);

        var result = await sut.SearchProductsAggregatedAsync(new SearchProductsQueryDto("unknown"));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task SearchProductsAggregated_WithEmptyQuery_ReturnsValidationFailure()
    {
        var sut = CreateService(enableLocalCaching: true);

        var result = await sut.SearchProductsAggregatedAsync(new SearchProductsQueryDto("   "));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Query", result.Error.Code);
    }

    [Fact]
    public async Task ImportExternalProduct_WhenAlreadyExistsByExternalId_ReturnsExistingWithoutAdding()
    {
        var existing = new Product
        {
            Id = Guid.NewGuid(),
            ExternalId = "spoonacular:55",
            Source = ProductSource.Spoonacular,
            Name = "Almond Butter",
            Calories = 614
        };

        _repositoryMock
            .Setup(r => r.GetByExternalIdAsync("spoonacular:55", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var sut = CreateService(enableLocalCaching: true);
        var dto = new ImportExternalProductDto("spoonacular:55", ProductSource.Spoonacular, "Almond Butter", "Nuts", 614, 21, 55, 19);

        var result = await sut.ImportExternalProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Created);
        Assert.Equal(existing.Id, result.Value.Product.Id);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportExternalProduct_WhenNewProductAndLocalCachingDisabled_PersistsAndReturnsCreatedTrue()
    {
        _repositoryMock
            .Setup(r => r.GetByExternalIdAsync("openfoodfacts:482777", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product?)null);

        var sut = CreateService(enableLocalCaching: false);
        var dto = new ImportExternalProductDto(
            "openfoodfacts:482777",
            ProductSource.OpenFoodFacts,
            "Greek Yogurt",
            "Dairy",
            59,
            10,
            0.4,
            3.6);

        var result = await sut.ImportExternalProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Created);
        Assert.NotEqual(Guid.Empty, result.Value.Product.Id);
        Assert.Equal("openfoodfacts:482777", result.Value.Product.ExternalId);
        _repositoryMock.Verify(
            r => r.AddAsync(It.Is<Product>(p => p.ExternalId == "openfoodfacts:482777"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SearchProductsAggregated_PersistsRestrictedForAndEvaluatesUserRestrictions()
    {
        var userId = Guid.NewGuid();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.UserId).Returns(userId);
        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.Role).Returns(UserRole.User);

        var profileService = new Mock<IUserProfileService>();
        profileService
            .Setup(p => p.GetActiveRestrictionsAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([DietaryRestriction.NutAllergy, DietaryRestriction.Vegan]);

        _repositoryMock
            .Setup(r => r.GetAllAsync("snack", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        _repositoryMock
            .Setup(r => r.GetByExternalIdAsync("openfoodfacts:482999", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product?)null);

        _externalAdapterMock
            .Setup(a => a.SearchProductsAsync("snack", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<ExternalProductDto>>(
            [
                new ExternalProductDto(
                    "openfoodfacts:482999",
                    ProductSource.OpenFoodFacts,
                    "Батончик енергетичний",
                    "Snacks",
                    420,
                    12,
                    18,
                    50,
                    RestrictedFor: [DietaryRestriction.NutAllergy, DietaryRestriction.Vegan])
            ]));

        var sut = new ProductService(
            _repositoryMock.Object,
            new CreateProductDtoValidator(),
            new SearchProductsQueryDtoValidator(),
            new ImportExternalProductDtoValidator(),
            _externalAdapterMock.Object,
            new ExternalFoodApiOptions { EnableLocalCaching = true },
            currentUser.Object,
            profileService.Object);

        var result = await sut.SearchProductsAggregatedAsync(new SearchProductsQueryDto("snack"));

        Assert.True(result.IsSuccess);
        var product = Assert.Single(result.Value);
        Assert.True(product.IsRestricted);
        Assert.Equal([DietaryRestriction.Vegan, DietaryRestriction.NutAllergy], product.MatchedRestrictions);
        _repositoryMock.Verify(
            r => r.AddAsync(
                It.Is<Product>(p =>
                    p.ExternalId == "openfoodfacts:482999" &&
                    p.RestrictedFor.Contains(DietaryRestriction.NutAllergy) &&
                    p.RestrictedFor.Contains(DietaryRestriction.Vegan)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ImportExternalProduct_PersistsRestrictedForAndEvaluatesUserRestrictions()
    {
        var userId = Guid.NewGuid();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.UserId).Returns(userId);
        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.Role).Returns(UserRole.User);

        var profileService = new Mock<IUserProfileService>();
        profileService
            .Setup(p => p.GetActiveRestrictionsAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([DietaryRestriction.LactoseFree]);

        _repositoryMock
            .Setup(r => r.GetByExternalIdAsync("openfoodfacts:482123", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product?)null);

        var sut = new ProductService(
            _repositoryMock.Object,
            new CreateProductDtoValidator(),
            new SearchProductsQueryDtoValidator(),
            new ImportExternalProductDtoValidator(),
            _externalAdapterMock.Object,
            new ExternalFoodApiOptions { EnableLocalCaching = true },
            currentUser.Object,
            profileService.Object);

        var dto = new ImportExternalProductDto(
            "openfoodfacts:482123",
            ProductSource.OpenFoodFacts,
            "Десерт ніжний",
            "Desserts",
            250,
            5,
            10,
            35,
            RestrictedFor: [DietaryRestriction.LactoseFree]);

        var result = await sut.ImportExternalProductAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Created);
        Assert.True(result.Value.Product.IsRestricted);
        Assert.Equal([DietaryRestriction.LactoseFree], result.Value.Product.MatchedRestrictions);
        Assert.Equal([DietaryRestriction.LactoseFree], result.Value.Product.RestrictedFor);
        _repositoryMock.Verify(
            r => r.AddAsync(
                It.Is<Product>(p => p.RestrictedFor.Contains(DietaryRestriction.LactoseFree)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SearchProductsAggregated_ReturnsFullRestrictedForSeparatelyFromMatchedRestrictionsAndPersistsMetadata()
    {
        var userId = Guid.NewGuid();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.UserId).Returns(userId);
        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.Role).Returns(UserRole.User);

        var profileService = new Mock<IUserProfileService>();
        profileService
            .Setup(p => p.GetActiveRestrictionsAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([DietaryRestriction.LactoseFree]);

        _repositoryMock
            .Setup(r => r.GetAllAsync("печиво", It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _repositoryMock
            .Setup(r => r.GetByExternalIdAsync("openfoodfacts:4820001112223", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product?)null);

        _externalAdapterMock
            .Setup(a => a.SearchProductsAsync("печиво", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<ExternalProductDto>>(
            [
                new ExternalProductDto(
                    "openfoodfacts:4820001112223",
                    ProductSource.OpenFoodFacts,
                    "Печиво з горіхами",
                    "Biscuits",
                    450,
                    7.5,
                    21.0,
                    58.0,
                    RestrictedFor: [DietaryRestriction.GlutenFree, DietaryRestriction.LactoseFree, DietaryRestriction.Vegan],
                    Brand: "Світоч",
                    IngredientsText: "Борошно пшеничне, молоко сухе, цукор",
                    Allergens: ["en:gluten", "en:milk"],
                    Traces: ["en:nuts"],
                    ImageUrl: "https://images.openfoodfacts.org/biscuits.jpg")
            ]));

        var sut = new ProductService(
            _repositoryMock.Object,
            new CreateProductDtoValidator(),
            new SearchProductsQueryDtoValidator(),
            new ImportExternalProductDtoValidator(),
            _externalAdapterMock.Object,
            new ExternalFoodApiOptions { EnableLocalCaching = true },
            currentUser.Object,
            profileService.Object);

        var result = await sut.SearchProductsAggregatedAsync(new SearchProductsQueryDto("печиво"));

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.True(dto.IsRestricted);
        Assert.Equal([DietaryRestriction.LactoseFree], dto.MatchedRestrictions);
        Assert.Equal(
            [DietaryRestriction.GlutenFree, DietaryRestriction.LactoseFree, DietaryRestriction.Vegan],
            dto.RestrictedFor);
        Assert.Equal("Світоч", dto.Brand);
        Assert.Equal("Борошно пшеничне, молоко сухе, цукор", dto.IngredientsText);
        Assert.Equal(["en:gluten", "en:milk"], dto.Allergens);
        Assert.Equal(["en:nuts"], dto.Traces);
        Assert.Equal("https://images.openfoodfacts.org/biscuits.jpg", dto.ImageUrl);

        _repositoryMock.Verify(
            r => r.AddAsync(
                It.Is<Product>(p =>
                    p.Brand == "Світоч" &&
                    p.IngredientsText == "Борошно пшеничне, молоко сухе, цукор" &&
                    p.Allergens.Contains("en:milk") &&
                    p.Traces.Contains("en:nuts") &&
                    p.ImageUrl == "https://images.openfoodfacts.org/biscuits.jpg"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetProductById_ReturnsRestrictedForAndMetadataEvenWhenUserHasNoRestrictions()
    {
        var productId = Guid.NewGuid();
        var product = new Product
        {
            Id = productId,
            Name = "Йогурт грецький",
            Category = "Dairy",
            Calories = 65,
            ProteinGrams = 9,
            FatGrams = 2,
            CarbsGrams = 3.5,
            Source = ProductSource.OpenFoodFacts,
            ExternalId = "openfoodfacts:482000123",
            RestrictedFor = [DietaryRestriction.LactoseFree, DietaryRestriction.Vegan],
            Brand = "Галичина",
            IngredientsText = "Молоко коров'яче, закваска",
            Allergens = ["en:milk"],
            Traces = ["en:nuts"],
            ImageUrl = "https://images.openfoodfacts.org/yogurt.jpg"
        };

        _repositoryMock
            .Setup(r => r.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(product);

        var sut = CreateService(enableLocalCaching: true);
        var result = await sut.GetProductByIdAsync(productId);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsRestricted);
        Assert.Null(result.Value.MatchedRestrictions);
        Assert.Equal([DietaryRestriction.LactoseFree, DietaryRestriction.Vegan], result.Value.RestrictedFor);
        Assert.Equal("Галичина", result.Value.Brand);
        Assert.Equal("Молоко коров'яче, закваска", result.Value.IngredientsText);
        Assert.Equal(["en:milk"], result.Value.Allergens);
        Assert.Equal(["en:nuts"], result.Value.Traces);
        Assert.Equal("https://images.openfoodfacts.org/yogurt.jpg", result.Value.ImageUrl);
    }

    private ProductService CreateService(bool enableLocalCaching) => new(
        _repositoryMock.Object,
        new CreateProductDtoValidator(),
        new SearchProductsQueryDtoValidator(),
        new ImportExternalProductDtoValidator(),
        _externalAdapterMock.Object,
        new ExternalFoodApiOptions { EnableLocalCaching = enableLocalCaching });
}
