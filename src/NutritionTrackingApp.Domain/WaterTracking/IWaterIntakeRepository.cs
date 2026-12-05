namespace NutritionTrackingApp.Domain.WaterTracking;

public interface IWaterIntakeRepository
{
    Task<WaterIntakeEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WaterIntakeEntry>> GetByDateAsync(DateOnly date, Guid? userId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WaterIntakeEntry>> GetByDateRangeAsync(DateOnly from, DateOnly to, Guid userId, CancellationToken cancellationToken = default);
    Task<WaterIntakeEntry> AddAsync(WaterIntakeEntry entry, CancellationToken cancellationToken = default);
    Task DeleteAsync(WaterIntakeEntry entry, CancellationToken cancellationToken = default);
}
