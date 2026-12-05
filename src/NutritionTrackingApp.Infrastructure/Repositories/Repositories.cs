using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;
using NutritionTrackingApp.Infrastructure.Data;

namespace NutritionTrackingApp.Infrastructure.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly NutritionDbContext _context;

    public ProductRepository(NutritionDbContext context)
    {
        _context = context;
    }

    public async Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<Product?> GetByExternalIdAsync(string externalId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(externalId))
            return null;

        var normalized = externalId.Trim().ToLower();
        return await _context.Products
            .FirstOrDefaultAsync(p => p.ExternalId != null && p.ExternalId.ToLower() == normalized, cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> GetAllAsync(string? searchTerm = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Products.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(term));
        }

        return await query.OrderBy(p => p.Name).ToListAsync(cancellationToken);
    }

    public async Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        await _context.Products.AddAsync(product, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return product;
    }

    public async Task<Product> UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        product.UpdatedAt = DateTime.UtcNow;
        _context.Products.Update(product);
        await _context.SaveChangesAsync(cancellationToken);
        return product;
    }

    public async Task DeleteAsync(Product product, CancellationToken cancellationToken = default)
    {
        _context.Products.Remove(product);
        await _context.SaveChangesAsync(cancellationToken);
    }
}

public class FoodDiaryRepository : IFoodDiaryRepository
{
    private readonly NutritionDbContext _context;

    public FoodDiaryRepository(NutritionDbContext context)
    {
        _context = context;
    }

    public async Task<FoodDiaryEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.FoodDiaryEntries.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<FoodDiaryEntry>> GetByDateRangeAsync(
        DateOnly from,
        DateOnly to,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _context.FoodDiaryEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.Date >= from && e.Date <= to)
            .OrderBy(e => e.Date)
            .ThenBy(e => e.MealType)
            .ThenBy(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<FoodDiaryEntry>> GetByDateAndMealTypeAsync(DateOnly date, MealType mealType, Guid? userId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.FoodDiaryEntries
            .AsNoTracking()
            .Where(e => e.Date == date && e.MealType == mealType);

        if (userId.HasValue)
        {
            query = query.Where(e => e.UserId == userId.Value);
        }

        return await query
            .OrderBy(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<FoodDiaryEntry> AddAsync(FoodDiaryEntry entry, CancellationToken cancellationToken = default)
    {
        await _context.FoodDiaryEntries.AddAsync(entry, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return entry;
    }

    public async Task<IReadOnlyList<FoodDiaryEntry>> AddRangeAsync(IEnumerable<FoodDiaryEntry> entries, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var entryList = entries.ToList();
        if (entryList.Count == 0)
        {
            return entryList;
        }

        await _context.FoodDiaryEntries.AddRangeAsync(entryList, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return entryList;
    }

    public async Task<FoodDiaryEntry> UpdateAsync(FoodDiaryEntry entry, CancellationToken cancellationToken = default)
    {
        entry.UpdatedAt = DateTime.UtcNow;
        _context.FoodDiaryEntries.Update(entry);
        await _context.SaveChangesAsync(cancellationToken);
        return entry;
    }

    public async Task DeleteAsync(FoodDiaryEntry entry, CancellationToken cancellationToken = default)
    {
        _context.FoodDiaryEntries.Remove(entry);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
