namespace NutritionTrackingApp.Domain.Analytics;

public interface IWeightRepository
{
    Task<WeightEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WeightEntry>> GetByDateRangeAsync(
        Guid userId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default);
    Task<WeightEntry?> GetLatestAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<WeightEntry> AddAsync(WeightEntry entry, CancellationToken cancellationToken = default);
    Task DeleteAsync(WeightEntry entry, CancellationToken cancellationToken = default);
}
