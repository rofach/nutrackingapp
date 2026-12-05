using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Infrastructure.Data;

namespace NutritionTrackingApp.Infrastructure.Analytics;

public class WeightRepository : IWeightRepository
{
    private readonly NutritionDbContext _context;

    public WeightRepository(NutritionDbContext context)
    {
        _context = context;
    }

    public async Task<WeightEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.WeightEntries
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<WeightEntry>> GetByDateRangeAsync(
        Guid userId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        return await _context.WeightEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.Date >= startDate && e.Date <= endDate)
            .OrderBy(e => e.Date)
            .ThenBy(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<WeightEntry?> GetLatestAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _context.WeightEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.Date)
            .ThenByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<WeightEntry> AddAsync(WeightEntry entry, CancellationToken cancellationToken = default)
    {
        await _context.WeightEntries.AddAsync(entry, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return entry;
    }

    public async Task DeleteAsync(WeightEntry entry, CancellationToken cancellationToken = default)
    {
        _context.WeightEntries.Remove(entry);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
