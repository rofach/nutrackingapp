using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.WaterTracking;

namespace NutritionTrackingApp.Application.WaterTracking;

public interface IWaterTrackingService
{
    Task<Result<WaterIntakeEntryResponseDto>> CreateEntryAsync(CreateWaterIntakeEntryDto dto, CancellationToken cancellationToken = default);
    Task<Result> DeleteEntryAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<DailyWaterProgressDto>> GetDailyProgressAsync(GetDailyWaterProgressQueryDto query, CancellationToken cancellationToken = default);
}

public sealed class WaterTrackingService : IWaterTrackingService
{
    private readonly IWaterIntakeRepository _waterIntakeRepository;
    private readonly IValidator<CreateWaterIntakeEntryDto> _createValidator;
    private readonly IValidator<GetDailyWaterProgressQueryDto> _progressValidator;
    private readonly ICurrentUserService? _currentUserService;

    public WaterTrackingService(IWaterIntakeRepository waterIntakeRepository)
        : this(
            waterIntakeRepository,
            new CreateWaterIntakeEntryDtoValidator(),
            new GetDailyWaterProgressQueryDtoValidator(),
            null)
    {
    }

    public WaterTrackingService(
        IWaterIntakeRepository waterIntakeRepository,
        IValidator<CreateWaterIntakeEntryDto> createValidator,
        IValidator<GetDailyWaterProgressQueryDto> progressValidator)
        : this(waterIntakeRepository, createValidator, progressValidator, null)
    {
    }

    [ActivatorUtilitiesConstructor]
    public WaterTrackingService(
        IWaterIntakeRepository waterIntakeRepository,
        IValidator<CreateWaterIntakeEntryDto> createValidator,
        IValidator<GetDailyWaterProgressQueryDto> progressValidator,
        ICurrentUserService? currentUserService)
    {
        _waterIntakeRepository = waterIntakeRepository ?? throw new ArgumentNullException(nameof(waterIntakeRepository));
        _createValidator = createValidator ?? throw new ArgumentNullException(nameof(createValidator));
        _progressValidator = progressValidator ?? throw new ArgumentNullException(nameof(progressValidator));
        _currentUserService = currentUserService;
    }

    public async Task<Result<WaterIntakeEntryResponseDto>> CreateEntryAsync(
        CreateWaterIntakeEntryDto dto,
        CancellationToken cancellationToken = default)
    {
        if (IsUnauthenticated())
            return Result.Failure<WaterIntakeEntryResponseDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (dto is null)
            return Result.Failure<WaterIntakeEntryResponseDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _createValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<WaterIntakeEntryResponseDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var consumedAtUtc = NormalizeToUtc(dto.ConsumedAt ?? DateTime.UtcNow);
        var effectiveDate = dto.Date ?? DateOnly.FromDateTime(consumedAtUtc);
        var effectiveAmountMl = dto.AmountMl ?? (int)dto.Preset!.Value;

        var entry = new WaterIntakeEntry
        {
            UserId = _currentUserService?.UserId ?? Guid.Empty,
            AmountMl = effectiveAmountMl,
            Date = effectiveDate,
            ConsumedAt = consumedAtUtc
        };

        var created = await _waterIntakeRepository.AddAsync(entry, cancellationToken);
        return Result.Success(MapToDto(created));
    }

    public async Task<Result> DeleteEntryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (IsUnauthenticated())
            return Result.Failure(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        var entry = await _waterIntakeRepository.GetByIdAsync(id, cancellationToken);
        if (entry is null)
            return Result.Failure(Error.NotFound("WaterIntakeEntryNotFound", $"Water intake entry with ID '{id}' was not found."));

        if (_currentUserService?.UserId is not null && entry.UserId != _currentUserService.UserId.Value)
            return Result.Failure(Error.Forbidden("WaterTracking.Forbidden", "You do not have permission to access this water intake entry."));

        await _waterIntakeRepository.DeleteAsync(entry, cancellationToken);
        return Result.Success();
    }

    public async Task<Result<DailyWaterProgressDto>> GetDailyProgressAsync(
        GetDailyWaterProgressQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (IsUnauthenticated())
            return Result.Failure<DailyWaterProgressDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (query is null)
            return Result.Failure<DailyWaterProgressDto>(Error.Validation("Query", "Query parameters cannot be null."));

        var validationResult = await _progressValidator.ValidateAsync(query, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<DailyWaterProgressDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var entries = await _waterIntakeRepository.GetByDateAsync(query.Date, _currentUserService?.UserId, cancellationToken);
        var entryDtos = entries
            .OrderBy(e => e.ConsumedAt)
            .ThenBy(e => e.Id)
            .Select(MapToDto)
            .ToList();

        var totalAmountMl = entries.Sum(e => e.AmountMl);
        var progressPercent = Math.Round((double)totalAmountMl / query.DailyGoalMl * 100.0, 1);
        var remainingMl = Math.Max(0, query.DailyGoalMl - totalAmountMl);

        return Result.Success(new DailyWaterProgressDto(
            query.Date,
            entryDtos,
            totalAmountMl,
            query.DailyGoalMl,
            progressPercent,
            remainingMl));
    }

    private bool IsUnauthenticated() =>
        _currentUserService is not null &&
        (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue || _currentUserService.UserId.Value == Guid.Empty);

    private static DateTime NormalizeToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static WaterIntakeEntryResponseDto MapToDto(WaterIntakeEntry entry) => new(
        entry.Id,
        entry.AmountMl,
        entry.Date,
        entry.ConsumedAt
    );
}
