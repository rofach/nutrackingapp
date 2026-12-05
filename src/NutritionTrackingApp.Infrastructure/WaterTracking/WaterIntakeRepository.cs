using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.WaterTracking;
using NutritionTrackingApp.Infrastructure.Data;

namespace NutritionTrackingApp.Infrastructure.WaterTracking;

public class WaterIntakeRepository : IWaterIntakeRepository
{
    private readonly NutritionDbContext _context;

    public WaterIntakeRepository(NutritionDbContext context)
    {
        _context = context;
    }

    public async Task<WaterIntakeEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.WaterIntakeEntries
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<WaterIntakeEntry>> GetByDateAsync(
        DateOnly date,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.WaterIntakeEntries
            .AsNoTracking()
            .Where(e => e.Date == date);

        if (userId.HasValue)
        {
            query = query.Where(e => e.UserId == userId.Value);
        }

        return await query
            .OrderBy(e => e.ConsumedAt)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WaterIntakeEntry>> GetByDateRangeAsync(
        DateOnly from,
        DateOnly to,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _context.WaterIntakeEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.Date >= from && e.Date <= to)
            .OrderBy(e => e.Date)
            .ThenBy(e => e.ConsumedAt)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<WaterIntakeEntry> AddAsync(WaterIntakeEntry entry, CancellationToken cancellationToken = default)
    {
        await _context.WaterIntakeEntries.AddAsync(entry, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return entry;
    }

    public async Task DeleteAsync(WaterIntakeEntry entry, CancellationToken cancellationToken = default)
    {
        _context.WaterIntakeEntries.Remove(entry);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
