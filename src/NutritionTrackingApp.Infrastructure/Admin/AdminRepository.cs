using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Admin;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.Data;

namespace NutritionTrackingApp.Infrastructure.Admin;

public sealed class AdminRepository : IAdminRepository
{
    private readonly NutritionDbContext _context;

    public AdminRepository(NutritionDbContext context)
    {
        _context = context;
    }

    public async Task AddAiUsageLogAsync(AiUsageLog log, CancellationToken cancellationToken = default)
    {
        await _context.AiUsageLogs.AddAsync(log, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<AdminOverviewSnapshot> GetOverviewAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var sevenDaysAgo = utcNow.AddDays(-7);
        var thirtyDaysAgo = utcNow.AddDays(-30);
        var sevenDaysAgoDate = DateOnly.FromDateTime(sevenDaysAgo);

        var totalUsers = await _context.Users.CountAsync(cancellationToken);
        var newUsers7 = await _context.Users.CountAsync(u => u.CreatedAt >= sevenDaysAgo, cancellationToken);
        var newUsers30 = await _context.Users.CountAsync(u => u.CreatedAt >= thirtyDaysAgo, cancellationToken);
        var adminsCount = await _context.Users.CountAsync(u => u.Role == UserRole.Admin, cancellationToken);

        var activeDiaryUsers = await _context.FoodDiaryEntries
            .Where(e => e.Date >= sevenDaysAgoDate)
            .Select(e => e.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var activeWaterUsers = await _context.WaterIntakeEntries
            .Where(e => e.ConsumedAt >= sevenDaysAgo)
            .Select(e => e.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var activeWeightUsers = await _context.WeightEntries
            .Where(e => e.Date >= sevenDaysAgoDate)
            .Select(e => e.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var activeAiUsers = await _context.AiUsageLogs
            .Where(e => e.CreatedAt >= sevenDaysAgo)
            .Select(e => e.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var activeUsersLast7Days = activeDiaryUsers
            .Concat(activeWaterUsers)
            .Concat(activeWeightUsers)
            .Concat(activeAiUsers)
            .Distinct()
            .Count();

        var totalFoodDiary = await _context.FoodDiaryEntries.CountAsync(cancellationToken);
        var foodDiary7 = await _context.FoodDiaryEntries.CountAsync(e => e.Date >= sevenDaysAgoDate, cancellationToken);
        var totalWater = await _context.WaterIntakeEntries.CountAsync(cancellationToken);
        var totalWeight = await _context.WeightEntries.CountAsync(cancellationToken);
        var totalLocalProducts = await _context.Products.CountAsync(p => p.Source == ProductSource.Local, cancellationToken);
        var totalExternalProducts = await _context.Products.CountAsync(p => p.Source != ProductSource.Local, cancellationToken);

        var aiLogs = await _context.AiUsageLogs
            .AsNoTracking()
            .Select(l => new
            {
                l.Provider,
                l.PromptTokens,
                l.CompletionTokens,
                l.TotalTokens,
                l.PromptInjectionDetected,
                l.WeightLossAdviceBlocked,
                l.IsSuccess,
                l.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var totalAiRequests = aiLogs.Count;
        var aiRequests7 = aiLogs.Count(l => l.CreatedAt >= sevenDaysAgo);
        var azureRequests = aiLogs.Count(l => l.Provider == "AzureOpenAI");
        var mockRequests = aiLogs.Count(l => l.Provider == "Mock");
        var blockedInjections = aiLogs.Count(l => l.PromptInjectionDetected);
        var criticalDeficitBlocked = aiLogs.Count(l => l.WeightLossAdviceBlocked && l.Provider == "Blocked");
        var failedRequests = aiLogs.Count(l => !l.IsSuccess);
        var totalPromptTokens = aiLogs.Sum(l => (long)l.PromptTokens);
        var totalCompletionTokens = aiLogs.Sum(l => (long)l.CompletionTokens);
        var totalTokens = aiLogs.Sum(l => (long)l.TotalTokens);
        var tokens7 = aiLogs.Where(l => l.CreatedAt >= sevenDaysAgo).Sum(l => (long)l.TotalTokens);

        return new AdminOverviewSnapshot(
            TotalUsers: totalUsers,
            NewUsersLast7Days: newUsers7,
            NewUsersLast30Days: newUsers30,
            ActiveUsersLast7Days: activeUsersLast7Days,
            AdminsCount: adminsCount,
            TotalFoodDiaryEntries: totalFoodDiary,
            FoodDiaryEntriesLast7Days: foodDiary7,
            TotalWaterEntries: totalWater,
            TotalWeightEntries: totalWeight,
            TotalLocalProducts: totalLocalProducts,
            TotalExternalCachedProducts: totalExternalProducts,
            TotalAiRequests: totalAiRequests,
            AiRequestsLast7Days: aiRequests7,
            AzureOpenAiRequests: azureRequests,
            MockAiRequests: mockRequests,
            BlockedInjectionRequests: blockedInjections,
            CriticalDeficitBlockedRequests: criticalDeficitBlocked,
            FailedAiRequests: failedRequests,
            TotalPromptTokens: totalPromptTokens,
            TotalCompletionTokens: totalCompletionTokens,
            TotalTokens: totalTokens,
            TokensLast7Days: tokens7);
    }

    public async Task<(IReadOnlyList<AdminUserSnapshot> Items, int TotalCount)> GetUsersPagedAsync(
        string? search,
        UserRole? role,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(u =>
                u.NormalizedEmail.Contains(term) ||
                (u.DisplayName != null && u.DisplayName.ToUpper().Contains(term)));
        }

        if (role.HasValue)
        {
            query = query.Where(u => u.Role == role.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.DisplayName,
                u.Role,
                u.ExternalProvider,
                u.CreatedAt
            })
            .ToListAsync(cancellationToken);

        if (users.Count == 0)
        {
            return ([], totalCount);
        }

        var userIds = users.Select(u => u.Id).ToList();

        var diaryStats = await _context.FoodDiaryEntries
            .AsNoTracking()
            .Where(e => userIds.Contains(e.UserId))
            .GroupBy(e => e.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count(), LastAt = g.Max(x => x.CreatedAt) })
            .ToDictionaryAsync(x => x.UserId, cancellationToken);

        var waterStats = await _context.WaterIntakeEntries
            .AsNoTracking()
            .Where(e => userIds.Contains(e.UserId))
            .GroupBy(e => e.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count(), LastAt = g.Max(x => x.ConsumedAt) })
            .ToDictionaryAsync(x => x.UserId, cancellationToken);

        var weightStats = await _context.WeightEntries
            .AsNoTracking()
            .Where(e => userIds.Contains(e.UserId))
            .GroupBy(e => e.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count(), LastAt = g.Max(x => x.CreatedAt) })
            .ToDictionaryAsync(x => x.UserId, cancellationToken);

        var aiStats = await _context.AiUsageLogs
            .AsNoTracking()
            .Where(e => userIds.Contains(e.UserId))
            .GroupBy(e => e.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                Count = g.Count(),
                TotalTokens = g.Sum(x => (long)x.TotalTokens),
                LastAt = g.Max(x => x.CreatedAt)
            })
            .ToDictionaryAsync(x => x.UserId, cancellationToken);

        var snapshots = users.Select(u =>
        {
            diaryStats.TryGetValue(u.Id, out var diary);
            waterStats.TryGetValue(u.Id, out var water);
            weightStats.TryGetValue(u.Id, out var weight);
            aiStats.TryGetValue(u.Id, out var ai);

            DateTime? lastActivity = MaxDate(diary?.LastAt, water?.LastAt, weight?.LastAt, ai?.LastAt);

            return new AdminUserSnapshot(
                UserId: u.Id,
                Email: u.Email,
                DisplayName: u.DisplayName,
                Role: u.Role,
                AuthProvider: string.IsNullOrWhiteSpace(u.ExternalProvider) ? "Local" : u.ExternalProvider,
                CreatedAtUtc: DateTime.SpecifyKind(u.CreatedAt, DateTimeKind.Utc),
                LastActivityAtUtc: lastActivity.HasValue
                    ? DateTime.SpecifyKind(lastActivity.Value, DateTimeKind.Utc)
                    : null,
                FoodDiaryEntriesCount: diary?.Count ?? 0,
                WaterEntriesCount: water?.Count ?? 0,
                WeightEntriesCount: weight?.Count ?? 0,
                AiRequestsCount: ai?.Count ?? 0,
                AiTotalTokens: ai?.TotalTokens ?? 0);
        }).ToList();

        return (snapshots, totalCount);
    }

    public async Task<AdminUserSnapshot?> GetUserSummaryByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.DisplayName,
                u.Role,
                u.ExternalProvider,
                u.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
            return null;

        var diaryDates = await _context.FoodDiaryEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .Select(e => e.CreatedAt)
            .ToListAsync(cancellationToken);

        var waterDates = await _context.WaterIntakeEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .Select(e => e.ConsumedAt)
            .ToListAsync(cancellationToken);

        var weightDates = await _context.WeightEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .Select(e => e.CreatedAt)
            .ToListAsync(cancellationToken);

        var aiLogs = await _context.AiUsageLogs
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .Select(e => new { e.TotalTokens, e.CreatedAt })
            .ToListAsync(cancellationToken);

        var lastActivity = MaxDate(
            diaryDates.Count > 0 ? diaryDates.Max() : null,
            waterDates.Count > 0 ? waterDates.Max() : null,
            weightDates.Count > 0 ? weightDates.Max() : null,
            aiLogs.Count > 0 ? aiLogs.Max(x => x.CreatedAt) : null);

        return new AdminUserSnapshot(
            UserId: user.Id,
            Email: user.Email,
            DisplayName: user.DisplayName,
            Role: user.Role,
            AuthProvider: string.IsNullOrWhiteSpace(user.ExternalProvider) ? "Local" : user.ExternalProvider,
            CreatedAtUtc: DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc),
            LastActivityAtUtc: lastActivity.HasValue
                ? DateTime.SpecifyKind(lastActivity.Value, DateTimeKind.Utc)
                : null,
            FoodDiaryEntriesCount: diaryDates.Count,
            WaterEntriesCount: waterDates.Count,
            WeightEntriesCount: weightDates.Count,
            AiRequestsCount: aiLogs.Count,
            AiTotalTokens: aiLogs.Sum(x => (long)x.TotalTokens));
    }

    public Task<int> CountAdminsAsync(CancellationToken cancellationToken = default) =>
        _context.Users.CountAsync(u => u.Role == UserRole.Admin, cancellationToken);

    private static DateTime? MaxDate(params DateTime?[] dates)
    {
        DateTime? max = null;
        foreach (var date in dates)
        {
            if (date.HasValue && (!max.HasValue || date.Value > max.Value))
                max = date.Value;
        }
        return max;
    }
}
