using System.Text.Json;
using FluentValidation;
using Microsoft.Extensions.Caching.Distributed;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Application.Users;

public interface IUserProfileService
{
    Task<Result<UserProfileDto>> GetCurrentProfileAsync(CancellationToken cancellationToken = default);
    Task<Result<UserProfileDto>> UpdateCurrentProfileAsync(UpdateUserProfileDto dto, CancellationToken cancellationToken = default);
    Task<Result<UserProfileDto>> UpdateDietaryRestrictionsAsync(UpdateDietaryRestrictionsDto dto, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DietaryRestriction>> GetActiveRestrictionsAsync(Guid userId, CancellationToken cancellationToken = default);
}

public class UserProfileService : IUserProfileService
{
    private static readonly TimeSpan ProfileCacheTtl = TimeSpan.FromMinutes(30);

    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly INutritionGoalService _nutritionGoalService;
    private readonly IDistributedCache _cache;
    private readonly IValidator<UpdateUserProfileDto> _updateProfileValidator;
    private readonly IValidator<UpdateDietaryRestrictionsDto> _updateRestrictionsValidator;

    public UserProfileService(
        IUserRepository userRepository,
        ICurrentUserService currentUserService,
        INutritionGoalService nutritionGoalService,
        IDistributedCache cache,
        IValidator<UpdateUserProfileDto> updateProfileValidator,
        IValidator<UpdateDietaryRestrictionsDto> updateRestrictionsValidator)
    {
        _userRepository = userRepository;
        _currentUserService = currentUserService;
        _nutritionGoalService = nutritionGoalService;
        _cache = cache;
        _updateProfileValidator = updateProfileValidator;
        _updateRestrictionsValidator = updateRestrictionsValidator;
    }

    public async Task<Result<UserProfileDto>> GetCurrentProfileAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
            return Result.Failure<UserProfileDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        var userId = _currentUserService.UserId.Value;
        var cached = await TryGetCachedProfileAsync(userId, cancellationToken);
        if (cached is not null)
            return Result.Success(cached);

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Result.Failure<UserProfileDto>(Error.NotFound("User.NotFound", "User profile was not found."));

        var dto = MapToDto(user);
        await CacheProfileAsync(dto, cancellationToken);
        return Result.Success(dto);
    }

    public async Task<Result<UserProfileDto>> UpdateCurrentProfileAsync(
        UpdateUserProfileDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
            return Result.Failure<UserProfileDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (dto is null)
            return Result.Failure<UserProfileDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _updateProfileValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<UserProfileDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var user = await _userRepository.GetByIdAsync(_currentUserService.UserId.Value, cancellationToken);
        if (user is null)
            return Result.Failure<UserProfileDto>(Error.NotFound("User.NotFound", "User profile was not found."));

        user.Profile ??= new UserProfile { UserId = user.Id };

        if (dto.DisplayName is not null)
            user.DisplayName = string.IsNullOrWhiteSpace(dto.DisplayName) ? null : dto.DisplayName.Trim();

        var profile = user.Profile;
        profile.Age = dto.Age;
        profile.Gender = dto.Gender;
        profile.HeightCm = dto.HeightCm;
        profile.WeightKg = dto.WeightKg;
        profile.ActivityLevel = dto.ActivityLevel;
        profile.Goal = dto.Goal;

        if (dto.DietaryRestrictions is not null)
            profile.DietaryRestrictions = dto.DietaryRestrictions.Distinct().ToList();

        if (HasCompleteAnthropometry(profile))
        {
            var calcResult = await _nutritionGoalService.CalculateGoalsAsync(
                new CalculateNutritionGoalDto(
                    profile.Gender!.Value,
                    profile.Age!.Value,
                    profile.WeightKg!.Value,
                    profile.HeightCm!.Value,
                    profile.ActivityLevel!.Value,
                    profile.Goal!.Value),
                cancellationToken);

            if (calcResult.IsFailure)
                return Result.Failure<UserProfileDto>(calcResult.Error);

            profile.DailyCalorieTarget = calcResult.Value.TargetCalories;
            profile.ProteinGrams = calcResult.Value.ProteinGrams;
            profile.FatGrams = calcResult.Value.FatGrams;
            profile.CarbsGrams = calcResult.Value.CarbsGrams;
            profile.IsDefaultCalorieTarget = false;
        }
        else
        {
            profile.DailyCalorieTarget = UserProfile.DefaultDailyCalorieTarget;
            profile.ProteinGrams = null;
            profile.FatGrams = null;
            profile.CarbsGrams = null;
            profile.IsDefaultCalorieTarget = true;
        }

        profile.UpdatedAt = DateTime.UtcNow;
        var updated = await _userRepository.UpdateAsync(user, cancellationToken);

        var resultDto = MapToDto(updated);
        await CacheProfileAsync(resultDto, cancellationToken);
        return Result.Success(resultDto);
    }

    public async Task<Result<UserProfileDto>> UpdateDietaryRestrictionsAsync(
        UpdateDietaryRestrictionsDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
            return Result.Failure<UserProfileDto>(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (dto is null)
            return Result.Failure<UserProfileDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _updateRestrictionsValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<UserProfileDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var user = await _userRepository.GetByIdAsync(_currentUserService.UserId.Value, cancellationToken);
        if (user is null)
            return Result.Failure<UserProfileDto>(Error.NotFound("User.NotFound", "User profile was not found."));

        user.Profile ??= new UserProfile { UserId = user.Id };
        user.Profile.DietaryRestrictions = dto.DietaryRestrictions.Distinct().ToList();
        user.Profile.UpdatedAt = DateTime.UtcNow;

        var updated = await _userRepository.UpdateAsync(user, cancellationToken);

        var resultDto = MapToDto(updated);
        await CacheProfileAsync(resultDto, cancellationToken);
        return Result.Success(resultDto);
    }

    public async Task<IReadOnlyList<DietaryRestriction>> GetActiveRestrictionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var cached = await TryGetCachedProfileAsync(userId, cancellationToken);
        if (cached is not null)
            return cached.DietaryRestrictions;

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Array.Empty<DietaryRestriction>();

        var dto = MapToDto(user);
        await CacheProfileAsync(dto, cancellationToken);
        return dto.DietaryRestrictions;
    }

    private static bool HasCompleteAnthropometry(UserProfile p) =>
        p.Age.HasValue &&
        p.Gender.HasValue &&
        p.HeightCm.HasValue &&
        p.WeightKg.HasValue &&
        p.ActivityLevel.HasValue &&
        p.Goal.HasValue;

    private async Task<UserProfileDto?> TryGetCachedProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        var json = await _cache.GetStringAsync(UserCacheKeys.Profile(userId), cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        return JsonSerializer.Deserialize<UserProfileDto>(json);
    }

    private async Task CacheProfileAsync(UserProfileDto dto, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(dto);
        await _cache.SetStringAsync(
            UserCacheKeys.Profile(dto.UserId),
            json,
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ProfileCacheTtl },
            cancellationToken);
    }

    public static UserProfileDto MapToDto(User user)
    {
        var profile = user.Profile ?? new UserProfile { UserId = user.Id };
        return new UserProfileDto(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Role,
            profile.Age,
            profile.Gender,
            profile.HeightCm,
            profile.WeightKg,
            profile.ActivityLevel,
            profile.Goal,
            profile.DailyCalorieTarget,
            profile.ProteinGrams,
            profile.FatGrams,
            profile.CarbsGrams,
            profile.IsDefaultCalorieTarget,
            profile.DietaryRestrictions.ToList());
    }
}
