using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Domain.Admin;

public record AdminOverviewSnapshot(
    int TotalUsers,
    int NewUsersLast7Days,
    int NewUsersLast30Days,
    int ActiveUsersLast7Days,
    int AdminsCount,
    int TotalFoodDiaryEntries,
    int FoodDiaryEntriesLast7Days,
    int TotalWaterEntries,
    int TotalWeightEntries,
    int TotalLocalProducts,
    int TotalExternalCachedProducts,
    int TotalAiRequests,
    int AiRequestsLast7Days,
    int AzureOpenAiRequests,
    int MockAiRequests,
    int BlockedInjectionRequests,
    int CriticalDeficitBlockedRequests,
    int FailedAiRequests,
    long TotalPromptTokens,
    long TotalCompletionTokens,
    long TotalTokens,
    long TokensLast7Days);

public record AdminUserSnapshot(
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

public interface IAdminRepository
{
    Task AddAiUsageLogAsync(AiUsageLog log, CancellationToken cancellationToken = default);
    Task<AdminOverviewSnapshot> GetOverviewAsync(DateTime utcNow, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<AdminUserSnapshot> Items, int TotalCount)> GetUsersPagedAsync(
        string? search,
        UserRole? role,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<AdminUserSnapshot?> GetUserSummaryByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<int> CountAdminsAsync(CancellationToken cancellationToken = default);
}
