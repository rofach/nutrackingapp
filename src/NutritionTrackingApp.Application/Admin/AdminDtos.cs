using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Admin;

public record AdminUsersOverviewDto(
    int Total,
    int NewLast7Days,
    int NewLast30Days,
    int ActiveLast7Days,
    int AdminsCount);

public record AdminActivityOverviewDto(
    int TotalFoodDiaryEntries,
    int FoodDiaryEntriesLast7Days,
    int TotalWaterEntries,
    int TotalWeightEntries,
    int TotalLocalProducts,
    int TotalExternalCachedProducts);

public record AdminAiUsageOverviewDto(
    int TotalRequests,
    int RequestsLast7Days,
    int AzureOpenAiRequests,
    int MockRequests,
    int BlockedInjectionRequests,
    int CriticalDeficitBlockedRequests,
    int FailedRequests,
    long TotalPromptTokens,
    long TotalCompletionTokens,
    long TotalTokens,
    long TokensLast7Days);

public record AdminOverviewDto(
    DateTime GeneratedAtUtc,
    AdminUsersOverviewDto Users,
    AdminActivityOverviewDto Activity,
    AdminAiUsageOverviewDto AiUsage);

public record AdminUsersQueryDto(
    string? Search = null,
    UserRole? Role = null,
    int Page = 1,
    int PageSize = 20);

public record AdminUserSummaryDto(
    Guid UserId,
    string Email,
    string? DisplayName,
    UserRole Role,
    string AuthProvider,
    DateTime CreatedAtUtc,
    DateTime? LastActivityAtUtc,
    int FoodDiaryEntriesCount,
    int WaterEntriesCount,
    int WeightEntriesCount,
    int AiRequestsCount,
    long AiTotalTokens);

public record PagedAdminUsersDto(
    IReadOnlyList<AdminUserSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public record UpdateUserRoleDto(UserRole Role);
