using FluentValidation;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Application.Analytics;

public interface IWeightTrackingService
{
    Task<Result<WeightEntryResponseDto>> CreateEntryAsync(
        CreateWeightEntryDto dto,
        CancellationToken cancellationToken = default);
    Task<Result> DeleteEntryAsync(
        Guid id,
        CancellationToken cancellationToken = default);
    Task<Result<WeightDynamicsDto>> GetWeightDynamicsAsync(
        GetWeightDynamicsQueryDto query,
        CancellationToken cancellationToken = default);
}

public sealed class WeightTrackingService : IWeightTrackingService
{
    private readonly IWeightRepository _weightRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IValidator<CreateWeightEntryDto> _createValidator;
    private readonly IValidator<GetWeightDynamicsQueryDto> _queryValidator;

    public WeightTrackingService(
        IWeightRepository weightRepository,
        ICurrentUserService currentUserService,
        IValidator<CreateWeightEntryDto> createValidator,
        IValidator<GetWeightDynamicsQueryDto> queryValidator)
    {
        _weightRepository = weightRepository;
        _currentUserService = currentUserService;
        _createValidator = createValidator;
        _queryValidator = queryValidator;
    }

    public async Task<Result<WeightEntryResponseDto>> CreateEntryAsync(
        CreateWeightEntryDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Result.Failure<WeightEntryResponseDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (dto is null)
            return Result.Failure<WeightEntryResponseDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _createValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<WeightEntryResponseDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var normalizedNote = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        var effectiveDate = dto.Date ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var entry = new WeightEntry
        {
            UserId = userId,
            Date = effectiveDate,
            WeightKg = Math.Round(dto.WeightKg, 2),
            Note = normalizedNote
        };

        var created = await _weightRepository.AddAsync(entry, cancellationToken);
        return Result.Success(MapToDto(created));
    }

    public async Task<Result> DeleteEntryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Result.Failure(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        var entry = await _weightRepository.GetByIdAsync(id, cancellationToken);
        if (entry is null || entry.UserId != userId)
            return Result.Failure(Error.NotFound("WeightEntryNotFound", $"Weight entry with ID '{id}' was not found."));

        await _weightRepository.DeleteAsync(entry, cancellationToken);
        return Result.Success();
    }

    public async Task<Result<WeightDynamicsDto>> GetWeightDynamicsAsync(
        GetWeightDynamicsQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Result.Failure<WeightDynamicsDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (query is null)
            return Result.Failure<WeightDynamicsDto>(Error.Validation("Query", "Query parameters cannot be null."));

        var validationResult = await _queryValidator.ValidateAsync(query, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<WeightDynamicsDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var entries = await _weightRepository.GetByDateRangeAsync(userId, query.StartDate, query.EndDate, cancellationToken);
        var ordered = entries
            .OrderBy(e => e.Date)
            .ThenBy(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .ToList();

        var entryDtos = ordered.Select(MapToDto).ToList();

        if (ordered.Count == 0)
        {
            return Result.Success(new WeightDynamicsDto(
                query.StartDate,
                query.EndDate,
                entryDtos,
                0,
                null,
                null,
                null,
                null,
                null,
                null));
        }

        var startWeight = ordered[0].WeightKg;
        var latestWeight = ordered[^1].WeightKg;
        var weightChange = Math.Round(latestWeight - startWeight, 2);
        var minWeight = ordered.Min(e => e.WeightKg);
        var maxWeight = ordered.Max(e => e.WeightKg);
        var avgWeight = Math.Round(ordered.Average(e => e.WeightKg), 2);

        return Result.Success(new WeightDynamicsDto(
            query.StartDate,
            query.EndDate,
            entryDtos,
            ordered.Count,
            startWeight,
            latestWeight,
            weightChange,
            minWeight,
            maxWeight,
            avgWeight));
    }

    private bool TryGetAuthenticatedUserId(out Guid userId)
    {
        if (_currentUserService.IsAuthenticated &&
            _currentUserService.UserId.HasValue &&
            _currentUserService.UserId.Value != Guid.Empty)
        {
            userId = _currentUserService.UserId.Value;
            return true;
        }

        userId = Guid.Empty;
        return false;
    }

    private static WeightEntryResponseDto MapToDto(WeightEntry entry) => new(
        entry.Id,
        entry.Date,
        entry.WeightKg,
        entry.Note,
        entry.CreatedAt);
}
