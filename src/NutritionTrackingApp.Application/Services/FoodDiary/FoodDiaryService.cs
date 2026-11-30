using FluentValidation;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Application.Services.FoodDiary;

public interface IFoodDiaryService
{
    Task<Result<FoodDiaryEntryResponseDto>> CreateEntryAsync(CreateFoodDiaryEntryDto dto, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<FoodDiaryEntryResponseDto>>> DuplicateMealAsync(DuplicateMealDto dto, CancellationToken cancellationToken = default);
    Task<Result> DeleteEntryAsync(Guid id, CancellationToken cancellationToken = default);
}

public class FoodDiaryService : IFoodDiaryService
{
    private readonly IFoodDiaryRepository _foodDiaryRepository;
    private readonly IProductRepository _productRepository;
    private readonly IValidator<CreateFoodDiaryEntryDto> _validator;
    private readonly ICurrentUserService? _currentUserService;

    public FoodDiaryService(
        IFoodDiaryRepository foodDiaryRepository,
        IProductRepository productRepository,
        IValidator<CreateFoodDiaryEntryDto> validator)
        : this(foodDiaryRepository, productRepository, validator, null)
    {
    }

    public FoodDiaryService(
        IFoodDiaryRepository foodDiaryRepository,
        IProductRepository productRepository,
        IValidator<CreateFoodDiaryEntryDto> validator,
        ICurrentUserService? currentUserService)
    {
        _foodDiaryRepository = foodDiaryRepository;
        _productRepository = productRepository;
        _validator = validator;
        _currentUserService = currentUserService;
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

    public Task<Result<IReadOnlyList<FoodDiaryEntryResponseDto>>> DuplicateMealAsync(DuplicateMealDto dto, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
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
