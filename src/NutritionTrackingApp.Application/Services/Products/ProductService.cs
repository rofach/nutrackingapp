using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Products;
using NutritionTrackingApp.Application.Users;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Application.Services;

public interface IProductService
{
    Task<Result<IReadOnlyList<ProductDto>>> GetProductsAsync(string? searchTerm = null, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<ProductDto>>> GetProductsAsync(string? searchTerm, bool excludeRestricted, CancellationToken cancellationToken = default);
    Task<Result<PagedResultDto<ProductDto>>> GetProductsPagedAsync(GetPagedProductsQueryDto queryDto, CancellationToken cancellationToken = default);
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
    private readonly IValidator<GetPagedProductsQueryDto> _pagedQueryValidator;
    private readonly IFoodExternalAdapter? _externalAdapter;
    private readonly ExternalFoodApiOptions _options;
    private readonly ICurrentUserService? _currentUserService;
    private readonly IUserProfileService? _userProfileService;

    public ProductService(
        IProductRepository productRepository,
        IValidator<CreateProductDto> validator)
        : this(
            productRepository,
            validator,
            new SearchProductsQueryDtoValidator(),
            new ImportExternalProductDtoValidator(),
            new GetPagedProductsQueryDtoValidator(),
            null,
            new ExternalFoodApiOptions(),
            null,
            null)
    {
    }

    public ProductService(
        IProductRepository productRepository,
        IValidator<CreateProductDto> validator,
        IValidator<SearchProductsQueryDto> searchValidator,
        IValidator<ImportExternalProductDto> importValidator,
        IFoodExternalAdapter? externalAdapter,
        ExternalFoodApiOptions options)
        : this(
            productRepository,
            validator,
            searchValidator,
            importValidator,
            new GetPagedProductsQueryDtoValidator(),
            externalAdapter,
            options,
            null,
            null)
    {
    }

    public ProductService(
        IProductRepository productRepository,
        IValidator<CreateProductDto> validator,
        IValidator<SearchProductsQueryDto> searchValidator,
        IValidator<ImportExternalProductDto> importValidator,
        IFoodExternalAdapter? externalAdapter,
        ExternalFoodApiOptions options,
        ICurrentUserService? currentUserService,
        IUserProfileService? userProfileService)
        : this(
            productRepository,
            validator,
            searchValidator,
            importValidator,
            new GetPagedProductsQueryDtoValidator(),
            externalAdapter,
            options,
            currentUserService,
            userProfileService)
    {
    }

    [ActivatorUtilitiesConstructor]
    public ProductService(
        IProductRepository productRepository,
        IValidator<CreateProductDto> validator,
        IValidator<SearchProductsQueryDto> searchValidator,
        IValidator<ImportExternalProductDto> importValidator,
        IValidator<GetPagedProductsQueryDto> pagedQueryValidator,
        IFoodExternalAdapter? externalAdapter,
        ExternalFoodApiOptions options,
        ICurrentUserService? currentUserService,
        IUserProfileService? userProfileService)
    {
        _productRepository = productRepository;
        _validator = validator;
        _searchValidator = searchValidator;
        _importValidator = importValidator;
        _pagedQueryValidator = pagedQueryValidator ?? throw new ArgumentNullException(nameof(pagedQueryValidator));
        _externalAdapter = externalAdapter;
        _options = options;
        _currentUserService = currentUserService;
        _userProfileService = userProfileService;
    }

    public Task<Result<IReadOnlyList<ProductDto>>> GetProductsAsync(
        string? searchTerm = null,
        CancellationToken cancellationToken = default) =>
        GetProductsAsync(searchTerm, false, cancellationToken);

    public async Task<Result<IReadOnlyList<ProductDto>>> GetProductsAsync(
        string? searchTerm,
        bool excludeRestricted,
        CancellationToken cancellationToken = default)
    {
        var products = await _productRepository.GetAllAsync(searchTerm, cancellationToken);
        var visible = products.Where(IsVisibleToCurrentUser);
        var restrictions = await GetCurrentUserRestrictionsAsync(cancellationToken);

        var dtos = visible
            .Select(p => ApplyRestrictions(MapToDto(p), p.RestrictedFor, restrictions))
            .Where(dto => !excludeRestricted || !dto.IsRestricted)
            .ToList();

        return Result.Success<IReadOnlyList<ProductDto>>(dtos);
    }

    public async Task<Result<PagedResultDto<ProductDto>>> GetProductsPagedAsync(
        GetPagedProductsQueryDto queryDto,
        CancellationToken cancellationToken = default)
    {
        if (queryDto is null)
            return Result.Failure<PagedResultDto<ProductDto>>(Error.Validation("Query", "Query parameters cannot be null."));

        var validationResult = await _pagedQueryValidator.ValidateAsync(queryDto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<PagedResultDto<ProductDto>>(
                Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var products = await _productRepository.GetAllAsync(queryDto.SearchTerm, cancellationToken);
        var visible = products.Where(IsVisibleToCurrentUser);
        var restrictions = await GetCurrentUserRestrictionsAsync(cancellationToken);

        var filtered = visible
            .Select(p => ApplyRestrictions(MapToDto(p), p.RestrictedFor, restrictions))
            .Where(dto => !queryDto.ExcludeRestricted || !dto.IsRestricted)
            .ToList();

        var totalCount = filtered.Count;
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)queryDto.PageSize);

        var items = filtered
            .Skip((queryDto.Page - 1) * queryDto.PageSize)
            .Take(queryDto.PageSize)
            .ToList();

        var hasPreviousPage = queryDto.Page > 1 && totalCount > 0;
        var hasNextPage = queryDto.Page < totalPages;

        return Result.Success(new PagedResultDto<ProductDto>(
            items,
            queryDto.Page,
            queryDto.PageSize,
            totalCount,
            totalPages,
            hasNextPage,
            hasPreviousPage));
    }

    public async Task<Result<ProductDto>> GetProductByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var product = await _productRepository.GetByIdAsync(id, cancellationToken);
        if (product == null || !IsVisibleToCurrentUser(product))
            return Result.Failure<ProductDto>(Error.NotFound("ProductNotFound", $"Product with ID '{id}' was not found."));

        var restrictions = await GetCurrentUserRestrictionsAsync(cancellationToken);
        return Result.Success(ApplyRestrictions(MapToDto(product), product.RestrictedFor, restrictions));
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
            CreatedByUserId = _currentUserService?.UserId,
            RestrictedFor = dto.RestrictedFor?.Distinct().ToList() ?? new List<DietaryRestriction>(),
            Micronutrients = MapToEntity(dto.Micronutrients)
        };

        var created = await _productRepository.AddAsync(product, cancellationToken);
        var restrictions = await GetCurrentUserRestrictionsAsync(cancellationToken);
        return Result.Success(ApplyRestrictions(MapToDto(created), created.RestrictedFor, restrictions));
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
        var restrictions = await GetCurrentUserRestrictionsAsync(cancellationToken);
        var localProducts = (await _productRepository.GetAllAsync(trimmedQuery, cancellationToken))
            .Where(IsVisibleToCurrentUser)
            .ToList();

        var merged = localProducts
            .Select(p => ApplyRestrictions(MapToDto(p), p.RestrictedFor, restrictions))
            .ToList();

        if (_externalAdapter is null)
            return Result.Success<IReadOnlyList<ProductDto>>(FilterIfRequested(merged, queryDto.ExcludeRestricted));

        var externalResult = await _externalAdapter.SearchProductsAsync(trimmedQuery, cancellationToken);
        if (externalResult.IsFailure)
        {
            if (merged.Count > 0)
                return Result.Success<IReadOnlyList<ProductDto>>(FilterIfRequested(merged, queryDto.ExcludeRestricted));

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
            IReadOnlyList<DietaryRestriction>? explicitRestrictions = null;

            if (_options.EnableLocalCaching && !string.IsNullOrWhiteSpace(external.ExternalId))
            {
                var existing = await _productRepository.GetByExternalIdAsync(external.ExternalId, cancellationToken);
                if (existing is not null)
                {
                    explicitRestrictions = existing.RestrictedFor.Count > 0
                        ? existing.RestrictedFor
                        : external.RestrictedFor;
                    dtoToAdd = MapToDto(existing) with
                    {
                        RestrictedFor = explicitRestrictions?.ToList() ?? [],
                        Brand = existing.Brand ?? TrimAndTruncate(external.Brand, 200),
                        IngredientsText = existing.IngredientsText ?? TrimAndTruncate(external.IngredientsText, 4000),
                        Allergens = existing.Allergens.Count > 0 ? existing.Allergens.ToList() : NormalizeTagList(external.Allergens),
                        Traces = existing.Traces.Count > 0 ? existing.Traces.ToList() : NormalizeTagList(external.Traces),
                        ImageUrl = existing.ImageUrl ?? TrimAndTruncate(external.ImageUrl, 1000)
                    };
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
                        RestrictedFor = external.RestrictedFor?.Distinct().ToList() ?? new List<DietaryRestriction>(),
                        Brand = TrimAndTruncate(external.Brand, 200),
                        IngredientsText = TrimAndTruncate(external.IngredientsText, 4000),
                        Allergens = NormalizeTagList(external.Allergens),
                        Traces = NormalizeTagList(external.Traces),
                        ImageUrl = TrimAndTruncate(external.ImageUrl, 1000),
                        Micronutrients = MapToEntity(external.Micronutrients)
                    };

                    var persisted = await _productRepository.AddAsync(entity, cancellationToken);
                    dtoToAdd = MapToDto(persisted);
                    explicitRestrictions = persisted.RestrictedFor;
                }
            }
            else
            {
                explicitRestrictions = external.RestrictedFor;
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
                    external.Micronutrients,
                    RestrictedFor: explicitRestrictions?.Distinct().ToList() ?? [],
                    Brand: TrimAndTruncate(external.Brand, 200),
                    IngredientsText: TrimAndTruncate(external.IngredientsText, 4000),
                    Allergens: NormalizeTagList(external.Allergens),
                    Traces: NormalizeTagList(external.Traces),
                    ImageUrl: TrimAndTruncate(external.ImageUrl, 1000));
            }

            merged.Add(ApplyRestrictions(dtoToAdd, explicitRestrictions, restrictions));

            if (!string.IsNullOrWhiteSpace(dtoToAdd.ExternalId))
                seenExternalIds.Add(dtoToAdd.ExternalId);
            seenNames.Add(dtoToAdd.Name.Trim());
        }

        return Result.Success<IReadOnlyList<ProductDto>>(FilterIfRequested(merged, queryDto.ExcludeRestricted));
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
        var restrictions = await GetCurrentUserRestrictionsAsync(cancellationToken);
        var existing = await _productRepository.GetByExternalIdAsync(trimmedExternalId, cancellationToken);
        if (existing is not null)
            return Result.Success(ApplyRestrictions(MapToDto(existing), existing.RestrictedFor, restrictions));

        if (!_options.EnableLocalCaching)
        {
            var uncachedDto = new ProductDto(
                Guid.Empty,
                dto.Name.Trim(),
                dto.Category,
                dto.Calories,
                dto.ProteinGrams,
                dto.FatGrams,
                dto.CarbsGrams,
                trimmedExternalId,
                dto.Source,
                dto.Micronutrients,
                RestrictedFor: dto.RestrictedFor?.Distinct().ToList() ?? [],
                Brand: TrimAndTruncate(dto.Brand, 200),
                IngredientsText: TrimAndTruncate(dto.IngredientsText, 4000),
                Allergens: NormalizeTagList(dto.Allergens),
                Traces: NormalizeTagList(dto.Traces),
                ImageUrl: TrimAndTruncate(dto.ImageUrl, 1000));

            return Result.Success(ApplyRestrictions(uncachedDto, dto.RestrictedFor, restrictions));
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
            RestrictedFor = dto.RestrictedFor?.Distinct().ToList() ?? new List<DietaryRestriction>(),
            Brand = TrimAndTruncate(dto.Brand, 200),
            IngredientsText = TrimAndTruncate(dto.IngredientsText, 4000),
            Allergens = NormalizeTagList(dto.Allergens),
            Traces = NormalizeTagList(dto.Traces),
            ImageUrl = TrimAndTruncate(dto.ImageUrl, 1000),
            Micronutrients = MapToEntity(dto.Micronutrients)
        };

        var created = await _productRepository.AddAsync(product, cancellationToken);
        return Result.Success(ApplyRestrictions(MapToDto(created), created.RestrictedFor, restrictions));
    }

    private bool IsVisibleToCurrentUser(Product product)
    {
        if (!product.CreatedByUserId.HasValue)
            return true;

        if (_currentUserService is null)
            return true;

        if (_currentUserService.Role == UserRole.Moderator)
            return true;

        return _currentUserService.UserId.HasValue && product.CreatedByUserId == _currentUserService.UserId;
    }

    private async Task<IReadOnlyList<DietaryRestriction>> GetCurrentUserRestrictionsAsync(CancellationToken cancellationToken)
    {
        if (_userProfileService is null || _currentUserService?.UserId is null)
            return Array.Empty<DietaryRestriction>();

        return await _userProfileService.GetActiveRestrictionsAsync(_currentUserService.UserId.Value, cancellationToken);
    }

    private static ProductDto ApplyRestrictions(
        ProductDto dto,
        IReadOnlyList<DietaryRestriction>? explicitRestrictions,
        IReadOnlyList<DietaryRestriction> userRestrictions)
    {
        var matched = DietaryRestrictionEvaluator.Evaluate(dto.Name, dto.Category, explicitRestrictions, userRestrictions);
        if (matched.Count == 0)
            return dto;

        return dto with
        {
            IsRestricted = true,
            MatchedRestrictions = matched
        };
    }

    private static IReadOnlyList<ProductDto> FilterIfRequested(List<ProductDto> products, bool excludeRestricted) =>
        excludeRestricted ? products.Where(p => !p.IsRestricted).ToList() : products;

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
        MapToDto(p.Micronutrients),
        p.CreatedByUserId,
        RestrictedFor: p.RestrictedFor.ToList(),
        Brand: p.Brand,
        IngredientsText: p.IngredientsText,
        Allergens: p.Allergens.ToList(),
        Traces: p.Traces.ToList(),
        ImageUrl: p.ImageUrl
    );

    private static string? TrimAndTruncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static List<string> NormalizeTagList(IReadOnlyList<string>? tags)
    {
        if (tags is null || tags.Count == 0)
            return new List<string>();

        return tags
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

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
