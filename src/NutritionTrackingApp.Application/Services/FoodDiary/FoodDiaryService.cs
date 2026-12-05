using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Application.Services.FoodDiary;

public interface IFoodDiaryService
{
    Task<Result<IReadOnlyList<FoodDiaryEntryResponseDto>>> GetEntriesAsync(GetFoodDiaryEntriesQueryDto query, CancellationToken cancellationToken = default);
    Task<Result<FoodDiaryEntryResponseDto>> CreateEntryAsync(CreateFoodDiaryEntryDto dto, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<FoodDiaryEntryResponseDto>>> DuplicateMealAsync(DuplicateMealDto dto, CancellationToken cancellationToken = default);
    Task<Result> DeleteEntryAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<FoodDiaryEntryResponseDto>> UpdateEntryAsync(Guid id, UpdateFoodDiaryEntryDto dto, CancellationToken cancellationToken = default);
}

public sealed class FoodDiaryService : IFoodDiaryService
{
    private readonly IFoodDiaryRepository _foodDiaryRepository;
    private readonly IProductRepository _productRepository;
    private readonly IValidator<CreateFoodDiaryEntryDto> _validator;
    private readonly IValidator<DuplicateMealDto> _duplicateMealValidator;
    private readonly IValidator<UpdateFoodDiaryEntryDto> _updateValidator;
    private readonly IValidator<GetFoodDiaryEntriesQueryDto> _getEntriesValidator;
    private readonly ICurrentUserService? _currentUserService;

    public FoodDiaryService(
        IFoodDiaryRepository foodDiaryRepository,
        IProductRepository productRepository,
        IValidator<CreateFoodDiaryEntryDto> validator)
        : this(foodDiaryRepository, productRepository, validator, new DuplicateMealDtoValidator(), null)
    {
    }

    public FoodDiaryService(
        IFoodDiaryRepository foodDiaryRepository,
        IProductRepository productRepository,
        IValidator<CreateFoodDiaryEntryDto> validator,
        ICurrentUserService? currentUserService)
        : this(foodDiaryRepository, productRepository, validator, new DuplicateMealDtoValidator(), currentUserService)
    {
    }

    public FoodDiaryService(
        IFoodDiaryRepository foodDiaryRepository,
        IProductRepository productRepository,
        IValidator<CreateFoodDiaryEntryDto> validator,
        IValidator<DuplicateMealDto> duplicateMealValidator,
        ICurrentUserService? currentUserService)
        : this(foodDiaryRepository, productRepository, validator, duplicateMealValidator, new UpdateFoodDiaryEntryDtoValidator(), currentUserService)
    {
    }

    public FoodDiaryService(
        IFoodDiaryRepository foodDiaryRepository,
        IProductRepository productRepository,
        IValidator<CreateFoodDiaryEntryDto> validator,
        IValidator<DuplicateMealDto> duplicateMealValidator,
        IValidator<UpdateFoodDiaryEntryDto> updateValidator,
        ICurrentUserService? currentUserService)
        : this(foodDiaryRepository, productRepository, validator, duplicateMealValidator, updateValidator, new GetFoodDiaryEntriesQueryDtoValidator(), currentUserService)
    {
    }

    [ActivatorUtilitiesConstructor]
    public FoodDiaryService(
        IFoodDiaryRepository foodDiaryRepository,
        IProductRepository productRepository,
        IValidator<CreateFoodDiaryEntryDto> validator,
        IValidator<DuplicateMealDto> duplicateMealValidator,
        IValidator<UpdateFoodDiaryEntryDto> updateValidator,
        IValidator<GetFoodDiaryEntriesQueryDto> getEntriesValidator,
        ICurrentUserService? currentUserService)
    {
        _updateValidator = updateValidator ?? throw new ArgumentNullException(nameof(updateValidator));
        _getEntriesValidator = getEntriesValidator ?? throw new ArgumentNullException(nameof(getEntriesValidator));
        _foodDiaryRepository = foodDiaryRepository ?? throw new ArgumentNullException(nameof(foodDiaryRepository));
        _productRepository = productRepository ?? throw new ArgumentNullException(nameof(productRepository));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _duplicateMealValidator = duplicateMealValidator ?? throw new ArgumentNullException(nameof(duplicateMealValidator));
        _currentUserService = currentUserService;
    }

    public async Task<Result<IReadOnlyList<FoodDiaryEntryResponseDto>>> GetEntriesAsync(
        GetFoodDiaryEntriesQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService is not null &&
            (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue || _currentUserService.UserId.Value == Guid.Empty))
            return Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (query is null)
            return Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(Error.Validation("Query", "Query parameters cannot be null."));

        var validationResult = await _getEntriesValidator.ValidateAsync(query, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var effectiveFrom = query.From ?? query.Date ?? query.To ?? today;
        var effectiveTo = query.To ?? query.Date ?? query.From ?? today;
        var userId = _currentUserService?.UserId ?? Guid.Empty;

        var entries = await _foodDiaryRepository.GetByDateRangeAsync(effectiveFrom, effectiveTo, userId, cancellationToken);
        return Result.Success<IReadOnlyList<FoodDiaryEntryResponseDto>>(entries.Select(MapToDto).ToList());
    }

    public async Task<Result<FoodDiaryEntryResponseDto>> CreateEntryAsync(CreateFoodDiaryEntryDto dto, CancellationToken cancellationToken = default)
    {
        if (_currentUserService is not null && (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue))
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (dto is null)
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _validator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var product = await _productRepository.GetByIdAsync(dto.ProductId, cancellationToken);
        if (product == null)
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.NotFound("ProductNotFound", $"Product with ID '{dto.ProductId}' was not found."));

        if (product.CreatedByUserId.HasValue &&
            _currentUserService?.UserId is not null &&
            product.CreatedByUserId != _currentUserService.UserId &&
            _currentUserService.Role != UserRole.Moderator)
        {
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.Forbidden("Product.Forbidden", "You do not have access to this custom product."));
        }

        var entry = new FoodDiaryEntry
        {
            UserId = _currentUserService?.UserId ?? Guid.Empty,
            ProductId = product.Id,
            ProductName = product.Name,
            Date = dto.Date,
            MealType = dto.MealType,
            WeightGrams = dto.WeightGrams,
            Calories = Scale(product.Calories, dto.WeightGrams),
            ProteinGrams = Scale(product.ProteinGrams, dto.WeightGrams),
            FatGrams = Scale(product.FatGrams, dto.WeightGrams),
            CarbsGrams = Scale(product.CarbsGrams, dto.WeightGrams)
        };

        var created = await _foodDiaryRepository.AddAsync(entry, cancellationToken);
        return Result.Success(MapToDto(created));
    }

    public async Task<Result<FoodDiaryEntryResponseDto>> UpdateEntryAsync(Guid id, UpdateFoodDiaryEntryDto dto, CancellationToken cancellationToken = default)
    {
        if (_currentUserService is not null && (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue))
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (dto is null)
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _updateValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var entry = await _foodDiaryRepository.GetByIdAsync(id, cancellationToken);
        if (entry == null)
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.NotFound("FoodDiaryEntryNotFound", $"Food diary entry with ID '{id}' was not found."));

        if (_currentUserService?.UserId is not null && entry.UserId != _currentUserService.UserId.Value)
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.Forbidden("FoodDiary.Forbidden", "You do not have permission to access this food diary entry."));

        var product = await _productRepository.GetByIdAsync(dto.ProductId, cancellationToken);
        if (product == null)
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.NotFound("ProductNotFound", $"Product with ID '{dto.ProductId}' was not found."));

        if (product.CreatedByUserId.HasValue &&
            _currentUserService?.UserId is not null &&
            product.CreatedByUserId != _currentUserService.UserId &&
            _currentUserService.Role != UserRole.Moderator)
        {
            return Result.Failure<FoodDiaryEntryResponseDto>(Error.Forbidden("Product.Forbidden", "You do not have access to this custom product."));
        }

        entry.ProductId = product.Id;
        entry.ProductName = product.Name;
        entry.Date = dto.Date;
        entry.MealType = dto.MealType;
        entry.WeightGrams = dto.WeightGrams;
        entry.Calories = Scale(product.Calories, dto.WeightGrams);
        entry.ProteinGrams = Scale(product.ProteinGrams, dto.WeightGrams);
        entry.FatGrams = Scale(product.FatGrams, dto.WeightGrams);
        entry.CarbsGrams = Scale(product.CarbsGrams, dto.WeightGrams);

        var updated = await _foodDiaryRepository.UpdateAsync(entry, cancellationToken);
        return Result.Success(MapToDto(updated));
    }

    public async Task<Result> DeleteEntryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (_currentUserService is not null && (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue))
            return Result.Failure(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        var entry = await _foodDiaryRepository.GetByIdAsync(id, cancellationToken);
        if (entry == null)
            return Result.Failure(Error.NotFound("FoodDiaryEntryNotFound", $"Food diary entry with ID '{id}' was not found."));

        if (_currentUserService?.UserId is not null && entry.UserId != _currentUserService.UserId.Value)
            return Result.Failure(Error.Forbidden("FoodDiary.Forbidden", "You do not have permission to access this food diary entry."));

        await _foodDiaryRepository.DeleteAsync(entry, cancellationToken);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<FoodDiaryEntryResponseDto>>> DuplicateMealAsync(DuplicateMealDto dto, CancellationToken cancellationToken = default)
    {
        if (_currentUserService is not null &&
            (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue || _currentUserService.UserId.Value == Guid.Empty))
            return Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (dto is null)
            return Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _duplicateMealValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var sourceEntries = await _foodDiaryRepository.GetByDateAndMealTypeAsync(
            dto.SourceDate,
            dto.SourceMealType,
            _currentUserService?.UserId,
            cancellationToken);

        if (sourceEntries.Count == 0)
        {
            return Result.Failure<IReadOnlyList<FoodDiaryEntryResponseDto>>(
                Error.NotFound(
                    "FoodDiaryMealNotFound",
                    $"No food diary entries were found for {dto.SourceDate:yyyy-MM-dd} ({dto.SourceMealType})."));
        }

        var targetMealType = dto.TargetMealType ?? dto.SourceMealType;
        var duplicatedEntries = sourceEntries.Select(source => new FoodDiaryEntry
        {
            UserId = _currentUserService?.UserId ?? source.UserId,
            ProductId = source.ProductId,
            ProductName = source.ProductName,
            Date = dto.TargetDate,
            MealType = targetMealType,
            WeightGrams = source.WeightGrams,
            Calories = source.Calories,
            ProteinGrams = source.ProteinGrams,
            FatGrams = source.FatGrams,
            CarbsGrams = source.CarbsGrams
        }).ToList();

        var created = await _foodDiaryRepository.AddRangeAsync(duplicatedEntries, cancellationToken);
        return Result.Success<IReadOnlyList<FoodDiaryEntryResponseDto>>(created.Select(MapToDto).ToList());
    }

    private static double Scale(double valuePer100g, double weightGrams) =>
        Math.Round(valuePer100g * weightGrams / 100.0, 1);

    private static FoodDiaryEntryResponseDto MapToDto(FoodDiaryEntry e) => new(
        e.Id,
        e.ProductId,
        e.ProductName,
        e.Date,
        e.MealType,
        e.WeightGrams,
        e.Calories,
        e.ProteinGrams,
        e.FatGrams,
        e.CarbsGrams
    );
}
