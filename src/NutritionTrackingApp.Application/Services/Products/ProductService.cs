using FluentValidation;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Application.Services;

public interface IProductService
{
    Task<Result<IReadOnlyList<ProductDto>>> GetProductsAsync(string? searchTerm = null, CancellationToken cancellationToken = default);
    Task<Result<ProductDto>> GetProductByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<ProductDto>> GetProductByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<Result<ProductDto>> CreateProductAsync(CreateProductDto dto, CancellationToken cancellationToken = default);
}

public class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly IValidator<CreateProductDto> _validator;

    public ProductService(
        IProductRepository productRepository,
        IValidator<CreateProductDto> validator)
    {
        _productRepository = productRepository;
        _validator = validator;
    }

    public async Task<Result<IReadOnlyList<ProductDto>>> GetProductsAsync(string? searchTerm = null, CancellationToken cancellationToken = default)
    {
        var products = await _productRepository.GetAllAsync(searchTerm, cancellationToken);
        var dtos = (IReadOnlyList<ProductDto>)products.Select(MapToDto).ToList();
        return Result.Success(dtos);
    }

    public async Task<Result<ProductDto>> GetProductByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var product = await _productRepository.GetByIdAsync(id, cancellationToken);
        if (product == null)
            return Result.Failure<ProductDto>(Error.NotFound("ProductNotFound", $"Product with ID '{id}' was not found."));

        return Result.Success(MapToDto(product));
    }

    public async Task<Result<ProductDto>> GetProductByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id) || !Guid.TryParse(id, out var guid))
            return Result.Failure<ProductDto>(Error.NotFound("ProductNotFound", $"Product with ID '{id}' was not found."));

        return await GetProductByIdAsync(guid, cancellationToken);
    }

    public async Task<Result<ProductDto>> CreateProductAsync(CreateProductDto dto, CancellationToken cancellationToken = default)
    {
        if (dto is null)
            return Result.Failure<ProductDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _validator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<ProductDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var product = new Product
        {
            Name = dto.Name.Trim(),
            Category = dto.Category,
            Calories = dto.Calories,
            ProteinGrams = dto.ProteinGrams,
            FatGrams = dto.FatGrams,
            CarbsGrams = dto.CarbsGrams
        };

        var created = await _productRepository.AddAsync(product, cancellationToken);
        return Result.Success(MapToDto(created));
    }

    private static ProductDto MapToDto(Product p) => new(
        p.Id,
        p.Name,
        p.Category,
        p.Calories,
        p.ProteinGrams,
        p.FatGrams,
        p.CarbsGrams
    );
}
