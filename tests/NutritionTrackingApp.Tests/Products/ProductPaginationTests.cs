using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Tests.Products;

public class ProductPaginationTests
{
    private readonly GetPagedProductsQueryDtoValidator _validator = new();
    private readonly Mock<IProductRepository> _repositoryMock = new();

    [Fact]
    public async Task Validator_WithDefaultValues_IsValid()
    {
        var result = await _validator.ValidateAsync(new GetPagedProductsQueryDto());

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Validator_WhenPageIsLessThanOne_FailsValidation(int page)
    {
        var result = await _validator.ValidateAsync(new GetPagedProductsQueryDto(Page: page));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetPagedProductsQueryDto.Page));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(101)]
    public async Task Validator_WhenPageSizeOutOfRange_FailsValidation(int pageSize)
    {
        var result = await _validator.ValidateAsync(new GetPagedProductsQueryDto(PageSize: pageSize));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetPagedProductsQueryDto.PageSize));
    }

    [Fact]
    public async Task Validator_WhenSearchTermExceeds200Chars_FailsValidation()
    {
        var longTerm = new string('a', 201);
        var result = await _validator.ValidateAsync(new GetPagedProductsQueryDto(SearchTerm: longTerm));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetPagedProductsQueryDto.SearchTerm));
    }

    [Fact]
    public async Task GetProductsPagedAsync_ReturnsCorrectSliceAndMetadata()
    {
        var allProducts = CreateSampleProducts(25);
        _repositoryMock
            .Setup(r => r.GetAllAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(allProducts);

        var sut = CreateService();

        var page1 = await sut.GetProductsPagedAsync(new GetPagedProductsQueryDto(Page: 1, PageSize: 10));
        var page2 = await sut.GetProductsPagedAsync(new GetPagedProductsQueryDto(Page: 2, PageSize: 10));
        var page3 = await sut.GetProductsPagedAsync(new GetPagedProductsQueryDto(Page: 3, PageSize: 10));

        Assert.True(page1.IsSuccess);
        Assert.Equal(10, page1.Value.Items.Count);
        Assert.Equal(25, page1.Value.TotalCount);
        Assert.Equal(3, page1.Value.TotalPages);
        Assert.False(page1.Value.HasPreviousPage);
        Assert.True(page1.Value.HasNextPage);

        Assert.True(page2.IsSuccess);
        Assert.Equal(10, page2.Value.Items.Count);
        Assert.Equal("Product 11", page2.Value.Items[0].Name);
        Assert.True(page2.Value.HasPreviousPage);
        Assert.True(page2.Value.HasNextPage);

        Assert.True(page3.IsSuccess);
        Assert.Equal(5, page3.Value.Items.Count);
        Assert.Equal("Product 21", page3.Value.Items[0].Name);
        Assert.True(page3.Value.HasPreviousPage);
        Assert.False(page3.Value.HasNextPage);
    }

    [Fact]
    public async Task GetProductsPagedAsync_WhenNoProducts_ReturnsEmptyItemsAndZeroTotalPages()
    {
        _repositoryMock
            .Setup(r => r.GetAllAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        var sut = CreateService();

        var result = await sut.GetProductsPagedAsync(new GetPagedProductsQueryDto(Page: 1, PageSize: 12));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
        Assert.Equal(0, result.Value.TotalPages);
        Assert.False(result.Value.HasPreviousPage);
        Assert.False(result.Value.HasNextPage);
    }

    [Fact]
    public async Task GetProductsPagedAsync_WhenPageExceedsTotalPages_ReturnsEmptyItemsWithMetadata()
    {
        _repositoryMock
            .Setup(r => r.GetAllAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateSampleProducts(5));

        var sut = CreateService();

        var result = await sut.GetProductsPagedAsync(new GetPagedProductsQueryDto(Page: 4, PageSize: 5));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(5, result.Value.TotalCount);
        Assert.Equal(1, result.Value.TotalPages);
        Assert.True(result.Value.HasPreviousPage);
        Assert.False(result.Value.HasNextPage);
    }

    [Fact]
    public async Task GetProductsPagedAsync_WhenValidationFails_ReturnsValidationErrorWithoutQueryingRepository()
    {
        var sut = CreateService();

        var result = await sut.GetProductsPagedAsync(new GetPagedProductsQueryDto(Page: 0, PageSize: 12));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        _repositoryMock.Verify(r => r.GetAllAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Controller_GetProductsPaged_Returns200OkWithPagedResult()
    {
        var serviceMock = new Mock<IProductService>();
        var expected = new PagedResultDto<ProductDto>(
            new List<ProductDto> { new(Guid.NewGuid(), "Oatmeal", "Grains", 389, 16.9, 6.9, 66.3) },
            Page: 1,
            PageSize: 12,
            TotalCount: 1,
            TotalPages: 1,
            HasNextPage: false,
            HasPreviousPage: false);

        serviceMock
            .Setup(s => s.GetProductsPagedAsync(
                It.Is<GetPagedProductsQueryDto>(q => q.Page == 1 && q.PageSize == 12 && q.SearchTerm == "oat"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(expected));

        var controller = new ProductsController(serviceMock.Object);

        var actionResult = await controller.GetProductsPaged("oat", false, 1, 12, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal(expected, okResult.Value);
    }

    [Fact]
    public async Task Controller_GetProductsPaged_WhenServiceReturnsValidationFailure_Returns400BadRequest()
    {
        var serviceMock = new Mock<IProductService>();
        serviceMock
            .Setup(s => s.GetProductsPagedAsync(It.IsAny<GetPagedProductsQueryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PagedResultDto<ProductDto>>(
                Error.Validation("Page", "Page must be at least 1.")));

        var controller = new ProductsController(serviceMock.Object);

        var actionResult = await controller.GetProductsPaged(null, false, 0, 12, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }

    private ProductService CreateService() =>
        new(
            _repositoryMock.Object,
            new CreateProductDtoValidator(),
            new SearchProductsQueryDtoValidator(),
            new ImportExternalProductDtoValidator(),
            _validator,
            null,
            new ExternalFoodApiOptions(),
            null,
            null);

    private static List<Product> CreateSampleProducts(int count) =>
        Enumerable.Range(1, count)
            .Select(i => new Product
            {
                Id = Guid.NewGuid(),
                Name = $"Product {i:D2}",
                Category = "Test",
                Calories = 100 + i,
                ProteinGrams = 10,
                FatGrams = 5,
                CarbsGrams = 15,
                Source = ProductSource.Local
            })
            .ToList();
}
