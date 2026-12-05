using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutritionTrackingApp.Api.Common;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Services;

namespace NutritionTrackingApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/products")]
public class ProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProductDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductDto>>> GetProducts(
        [FromQuery] string? searchTerm,
        CancellationToken cancellationToken,
        [FromQuery] bool excludeRestricted = false)
    {
        var result = excludeRestricted
            ? await _productService.GetProductsAsync(searchTerm, true, cancellationToken)
            : await _productService.GetProductsAsync(searchTerm, cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("paged")]
    [ProducesResponseType(typeof(PagedResultDto<ProductDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResultDto<ProductDto>>> GetProductsPaged(
        [FromQuery] string? searchTerm = null,
        [FromQuery] bool excludeRestricted = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken cancellationToken = default)
    {
        var result = await _productService.GetProductsPagedAsync(
            new GetPagedProductsQueryDto(searchTerm, excludeRestricted, page, pageSize),
            cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("search")]
    [ProducesResponseType(typeof(IReadOnlyList<ProductDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<ProductDto>>> SearchProducts(
        [FromQuery] string? query,
        CancellationToken cancellationToken,
        [FromQuery] bool excludeRestricted = false)
    {
        var result = await _productService.SearchProductsAggregatedAsync(
            new SearchProductsQueryDto(query ?? string.Empty, excludeRestricted),
            cancellationToken);
        return result.ToActionResult();
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ProductDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> GetProductById(string id, CancellationToken cancellationToken)
    {
        var result = await _productService.GetProductByIdAsync(id, cancellationToken);
        return result.ToActionResult();
    }

    [HttpPost]
    [ProducesResponseType(typeof(ProductDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductDto>> CreateProduct(
        [FromBody] CreateProductDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _productService.CreateProductAsync(dto, cancellationToken);
        return result.ToCreatedAtActionResult(nameof(GetProductById), p => new { id = p.Id });
    }

    [HttpPost("import")]
    [ProducesResponseType(typeof(ProductDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProductDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductDto>> ImportExternalProduct(
        [FromBody] ImportExternalProductDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _productService.ImportExternalProductAsync(dto, cancellationToken);
        return result.ToCreatedOrOkAtActionResult(
            r => r.Created,
            r => r.Product,
            nameof(GetProductById),
            p => new { id = p.Id });
    }
}
