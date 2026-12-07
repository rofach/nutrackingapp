using FluentValidation;
using Microsoft.Extensions.Caching.Distributed;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.Users;
using NutritionTrackingApp.Domain.Admin;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Application.Admin;

public interface IAdminService
{
    Task<Result<AdminOverviewDto>> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<Result<PagedAdminUsersDto>> GetUsersAsync(AdminUsersQueryDto query, CancellationToken cancellationToken = default);
    Task<Result<AdminUserSummaryDto>> UpdateUserRoleAsync(Guid userId, UpdateUserRoleDto dto, CancellationToken cancellationToken = default);
    Task<Result> DeleteUserAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed class AdminService : IAdminService
{
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDistributedCache _cache;
    private readonly IValidator<AdminUsersQueryDto> _usersQueryValidator;
    private readonly IValidator<UpdateUserRoleDto> _updateRoleValidator;

    public AdminService(
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        ICurrentUserService currentUserService,
        IDistributedCache cache,
        IValidator<AdminUsersQueryDto> usersQueryValidator,
        IValidator<UpdateUserRoleDto> updateRoleValidator)
    {
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _currentUserService = currentUserService;
        _cache = cache;
        _usersQueryValidator = usersQueryValidator;
        _updateRoleValidator = updateRoleValidator;
    }

    public async Task<Result<AdminOverviewDto>> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var snapshot = await _adminRepository.GetOverviewAsync(now, cancellationToken);

        var dto = new AdminOverviewDto(
            GeneratedAtUtc: now,
            Users: new AdminUsersOverviewDto(
                snapshot.TotalUsers,
                snapshot.NewUsersLast7Days,
                snapshot.NewUsersLast30Days,
                snapshot.ActiveUsersLast7Days,
                snapshot.AdminsCount),
            Activity: new AdminActivityOverviewDto(
                snapshot.TotalFoodDiaryEntries,
                snapshot.FoodDiaryEntriesLast7Days,
                snapshot.TotalWaterEntries,
                snapshot.TotalWeightEntries,
                snapshot.TotalLocalProducts,
                snapshot.TotalExternalCachedProducts),
            AiUsage: new AdminAiUsageOverviewDto(
                snapshot.TotalAiRequests,
                snapshot.AiRequestsLast7Days,
                snapshot.AzureOpenAiRequests,
                snapshot.MockAiRequests,
                snapshot.BlockedInjectionRequests,
                snapshot.CriticalDeficitBlockedRequests,
                snapshot.FailedAiRequests,
                snapshot.TotalPromptTokens,
                snapshot.TotalCompletionTokens,
                snapshot.TotalTokens,
                snapshot.TokensLast7Days));

        return Result.Success(dto);
    }

    public async Task<Result<PagedAdminUsersDto>> GetUsersAsync(
        AdminUsersQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (query is null)
            return Result.Failure<PagedAdminUsersDto>(Error.Validation("Query", "Query parameters cannot be null."));

        var validationResult = await _usersQueryValidator.ValidateAsync(query, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<PagedAdminUsersDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var (items, totalCount) = await _adminRepository.GetUsersPagedAsync(
            query.Search?.Trim(),
            query.Role,
            query.Page,
            query.PageSize,
            cancellationToken);

        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)query.PageSize);

        var dtos = items.Select(MapUserSummary).ToList();
        return Result.Success(new PagedAdminUsersDto(dtos, query.Page, query.PageSize, totalCount, totalPages));
    }

    public async Task<Result<AdminUserSummaryDto>> UpdateUserRoleAsync(
        Guid userId,
        UpdateUserRoleDto dto,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return Result.Failure<AdminUserSummaryDto>(Error.Validation("UserId", "User ID is required."));

        if (dto is null)
            return Result.Failure<AdminUserSummaryDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _updateRoleValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<AdminUserSummaryDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        if (_currentUserService.UserId.HasValue &&
            _currentUserService.UserId.Value == userId &&
            dto.Role != UserRole.Admin)
        {
            return Result.Failure<AdminUserSummaryDto>(
                Error.Validation("Admin.SelfRoleChangeNotAllowed", "Administrators cannot downgrade their own role."));
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Result.Failure<AdminUserSummaryDto>(Error.NotFound("User.NotFound", "User was not found."));

        if (user.Role == UserRole.Admin && dto.Role != UserRole.Admin)
        {
            var adminsCount = await _adminRepository.CountAdminsAsync(cancellationToken);
            if (adminsCount <= 1)
            {
                return Result.Failure<AdminUserSummaryDto>(
                    Error.Validation("Admin.LastAdminProtected", "Cannot demote the last remaining administrator."));
            }
        }

        user.Role = dto.Role;
        await _userRepository.UpdateAsync(user, cancellationToken);
        await _cache.RemoveAsync(UserCacheKeys.Profile(userId), cancellationToken);
        await _cache.RemoveAsync(UserCacheKeys.Session(userId), cancellationToken);

        var summary = await _adminRepository.GetUserSummaryByIdAsync(userId, cancellationToken);
        if (summary is null)
            return Result.Failure<AdminUserSummaryDto>(Error.NotFound("User.NotFound", "User was not found."));

        return Result.Success(MapUserSummary(summary));
    }

    public async Task<Result> DeleteUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return Result.Failure(Error.Validation("UserId", "User ID is required."));

        if (_currentUserService.UserId.HasValue && _currentUserService.UserId.Value == userId)
        {
            return Result.Failure(
                Error.Validation("Admin.SelfDeleteNotAllowed", "Administrators cannot delete their own account from the admin panel."));
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Result.Failure(Error.NotFound("User.NotFound", "User was not found."));

        if (user.Role == UserRole.Admin)
        {
            var adminsCount = await _adminRepository.CountAdminsAsync(cancellationToken);
            if (adminsCount <= 1)
            {
                return Result.Failure(
                    Error.Validation("Admin.LastAdminProtected", "Cannot delete the last remaining administrator."));
            }
        }

        await _userRepository.DeleteAccountDataAsync(userId, cancellationToken);
        await _cache.RemoveAsync(UserCacheKeys.Profile(userId), cancellationToken);
        await _cache.RemoveAsync(UserCacheKeys.Session(userId), cancellationToken);

        return Result.Success();
    }

    private static AdminUserSummaryDto MapUserSummary(AdminUserSnapshot snapshot) =>
        new(
            snapshot.UserId,
            snapshot.Email,
            snapshot.DisplayName,
            snapshot.Role,
            snapshot.AuthProvider,
            snapshot.CreatedAtUtc,
            snapshot.LastActivityAtUtc,
            snapshot.FoodDiaryEntriesCount,
            snapshot.WaterEntriesCount,
            snapshot.WeightEntriesCount,
            snapshot.AiRequestsCount,
            snapshot.AiTotalTokens);
}
