using FluentValidation;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Products;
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
    Task<Result<IReadOnlyList<ProductDto>>> SearchProductsAggregatedAsync(SearchProductsQueryDto queryDto, CancellationToken cancellationToken = default);
    Task<Result<ProductDto>> ImportExternalProductAsync(ImportExternalProductDto dto, CancellationToken cancellationToken = default);
}

public class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly IValidator<CreateProductDto> _validator;
    private readonly IValidator<SearchProductsQueryDto> _searchValidator;
    private readonly IValidator<ImportExternalProductDto> _importValidator;
    private readonly IFoodExternalAdapter? _externalAdapter;
    private readonly ExternalFoodApiOptions _options;

    public ProductService(
        IProductRepository productRepository,
        IValidator<CreateProductDto> validator)
        : this(
            productRepository,
            validator,
            new SearchProductsQueryDtoValidator(),
            new ImportExternalProductDtoValidator(),
            null,
            new ExternalFoodApiOptions())
    {
    }

    public ProductService(
        IProductRepository productRepository,
        IValidator<CreateProductDto> validator,
        IValidator<SearchProductsQueryDto> searchValidator,
        IValidator<ImportExternalProductDto> importValidator,
        IFoodExternalAdapter? externalAdapter,
        ExternalFoodApiOptions options)
    {
        _productRepository = productRepository;
        _validator = validator;
        _searchValidator = searchValidator;
        _importValidator = importValidator;
        _externalAdapter = externalAdapter;
        _options = options;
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
            CarbsGrams = dto.CarbsGrams,
            Micronutrients = MapToEntity(dto.Micronutrients)
        };

        var created = await _productRepository.AddAsync(product, cancellationToken);
        return Result.Success(MapToDto(created));
    }

    public async Task<Result<IReadOnlyList<ProductDto>>> SearchProductsAggregatedAsync(
        SearchProductsQueryDto queryDto,
        CancellationToken cancellationToken = default)
    {
        if (queryDto is null)
            return Result.Failure<IReadOnlyList<ProductDto>>(Error.Validation("Query", "Search query is required."));

        var validationResult = await _searchValidator.ValidateAsync(queryDto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<IReadOnlyList<ProductDto>>(
                Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var trimmedQuery = queryDto.Query.Trim();
        var localProducts = await _productRepository.GetAllAsync(trimmedQuery, cancellationToken);
        var merged = localProducts.Select(MapToDto).ToList();

        if (_externalAdapter is null)
            return Result.Success<IReadOnlyList<ProductDto>>(merged);

        var externalResult = await _externalAdapter.SearchProductsAsync(trimmedQuery, cancellationToken);
        if (externalResult.IsFailure)
        {
            if (merged.Count > 0)
                return Result.Success<IReadOnlyList<ProductDto>>(merged);

            return Result.Failure<IReadOnlyList<ProductDto>>(externalResult.Error);
        }

        var seenExternalIds = new HashSet<string>(
            merged.Where(p => !string.IsNullOrWhiteSpace(p.ExternalId)).Select(p => p.ExternalId!),
            StringComparer.OrdinalIgnoreCase);

        var seenNames = new HashSet<string>(
            merged.Select(p => p.Name.Trim()),
            StringComparer.OrdinalIgnoreCase);

        foreach (var external in externalResult.Value)
        {
            var trimmedName = external.Name.Trim();
            if (string.IsNullOrWhiteSpace(trimmedName))
                continue;

            if (!string.IsNullOrWhiteSpace(external.ExternalId) && seenExternalIds.Contains(external.ExternalId))
                continue;

            if (seenNames.Contains(trimmedName))
                continue;

            ProductDto dtoToAdd;
            if (_options.EnableLocalCaching && !string.IsNullOrWhiteSpace(external.ExternalId))
            {
                var existing = await _productRepository.GetByExternalIdAsync(external.ExternalId, cancellationToken);
                if (existing is not null)
                {
                    dtoToAdd = MapToDto(existing);
                }
                else
                {
                    var entity = new Product
                    {
                        Name = trimmedName,
                        Category = external.Category,
                        Calories = external.Calories,
                        ProteinGrams = external.ProteinGrams,
                        FatGrams = external.FatGrams,
                        CarbsGrams = external.CarbsGrams,
                        ExternalId = external.ExternalId.Trim(),
                        Source = external.Source,
                        Micronutrients = MapToEntity(external.Micronutrients)
                    };

                    var persisted = await _productRepository.AddAsync(entity, cancellationToken);
                    dtoToAdd = MapToDto(persisted);
                }
            }
            else
            {
                dtoToAdd = new ProductDto(
                    Guid.Empty,
                    trimmedName,
                    external.Category,
                    external.Calories,
                    external.ProteinGrams,
                    external.FatGrams,
                    external.CarbsGrams,
                    external.ExternalId,
                    external.Source,
                    external.Micronutrients);
            }

            merged.Add(dtoToAdd);

            if (!string.IsNullOrWhiteSpace(dtoToAdd.ExternalId))
                seenExternalIds.Add(dtoToAdd.ExternalId);
            seenNames.Add(dtoToAdd.Name.Trim());
        }

        return Result.Success<IReadOnlyList<ProductDto>>(merged);
    }

    public async Task<Result<ProductDto>> ImportExternalProductAsync(
        ImportExternalProductDto dto,
        CancellationToken cancellationToken = default)
    {
        if (dto is null)
            return Result.Failure<ProductDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _importValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<ProductDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var trimmedExternalId = dto.ExternalId.Trim();
        var existing = await _productRepository.GetByExternalIdAsync(trimmedExternalId, cancellationToken);
        if (existing is not null)
            return Result.Success(MapToDto(existing));

        if (!_options.EnableLocalCaching)
        {
            return Result.Success(new ProductDto(
                Guid.Empty,
                dto.Name.Trim(),
                dto.Category,
                dto.Calories,
                dto.ProteinGrams,
                dto.FatGrams,
                dto.CarbsGrams,
                trimmedExternalId,
                dto.Source,
                dto.Micronutrients));
        }

        var product = new Product
        {
            Name = dto.Name.Trim(),
            Category = dto.Category,
            Calories = dto.Calories,
            ProteinGrams = dto.ProteinGrams,
            FatGrams = dto.FatGrams,
            CarbsGrams = dto.CarbsGrams,
            ExternalId = trimmedExternalId,
            Source = dto.Source,
            Micronutrients = MapToEntity(dto.Micronutrients)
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
        p.CarbsGrams,
        p.ExternalId,
        p.Source,
        MapToDto(p.Micronutrients)
    );

    private static ProductMicronutrientsDto? MapToDto(ProductMicronutrients? m)
    {
        if (m is null)
            return null;

        if (m.VitaminAMcg is null &&
            m.VitaminCMg is null &&
            m.VitaminDMcg is null &&
            m.VitaminB12Mcg is null &&
            m.CalciumMg is null &&
            m.IronMg is null &&
            m.PotassiumMg is null &&
            m.SodiumMg is null)
        {
            return null;
        }

        return new ProductMicronutrientsDto(
            m.VitaminAMcg,
            m.VitaminCMg,
            m.VitaminDMcg,
            m.VitaminB12Mcg,
            m.CalciumMg,
            m.IronMg,
            m.PotassiumMg,
            m.SodiumMg);
    }

    private static ProductMicronutrients? MapToEntity(ProductMicronutrientsDto? dto)
    {
        if (dto is null)
            return null;

        return new ProductMicronutrients
        {
            VitaminAMcg = dto.VitaminAMcg,
            VitaminCMg = dto.VitaminCMg,
            VitaminDMcg = dto.VitaminDMcg,
            VitaminB12Mcg = dto.VitaminB12Mcg,
            CalciumMg = dto.CalciumMg,
            IronMg = dto.IronMg,
            PotassiumMg = dto.PotassiumMg,
            SodiumMg = dto.SodiumMg
        };
    }
}
