using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Interfaces;
using NutritionTrackingApp.Infrastructure.Data;

namespace NutritionTrackingApp.Infrastructure.Repositories;

public class UserRepository : IUserRepository
{
    private readonly NutritionDbContext _context;

    public UserRepository(NutritionDbContext context)
    {
        _context = context;
    }

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .Include(u => u.Profile)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
    }

    public async Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .Include(u => u.Profile)
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
    }

    public async Task<User?> GetByExternalLoginAsync(
        string provider,
        string subjectId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .Include(u => u.Profile)
            .FirstOrDefaultAsync(
                u => u.ExternalProvider == provider && u.ExternalSubjectId == subjectId,
                cancellationToken);
    }

    public async Task<User> AddAsync(User user, CancellationToken cancellationToken = default)
    {
        await _context.Users.AddAsync(user, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return user;
    }

    public async Task<User> UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        user.UpdatedAt = DateTime.UtcNow;
        _context.Users.Update(user);
        await _context.SaveChangesAsync(cancellationToken);
        return user;
    }

    public async Task DeleteAccountDataAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var diaryEntries = await _context.FoodDiaryEntries
            .Where(e => e.UserId == userId)
            .ToListAsync(cancellationToken);
        if (diaryEntries.Count > 0)
            _context.FoodDiaryEntries.RemoveRange(diaryEntries);

        var waterEntries = await _context.WaterIntakeEntries
            .Where(e => e.UserId == userId)
            .ToListAsync(cancellationToken);
        if (waterEntries.Count > 0)
            _context.WaterIntakeEntries.RemoveRange(waterEntries);

        var weightEntries = await _context.WeightEntries
            .Where(e => e.UserId == userId)
            .ToListAsync(cancellationToken);
        if (weightEntries.Count > 0)
            _context.WeightEntries.RemoveRange(weightEntries);

        var customProducts = await _context.Products
            .Where(p => p.CreatedByUserId == userId)
            .ToListAsync(cancellationToken);
        if (customProducts.Count > 0)
            _context.Products.RemoveRange(customProducts);

        var aiUsageLogs = await _context.AiUsageLogs
            .Where(l => l.UserId == userId)
            .ToListAsync(cancellationToken);
        if (aiUsageLogs.Count > 0)
            _context.AiUsageLogs.RemoveRange(aiUsageLogs);

        var user = await _context.Users
            .Include(u => u.Profile)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is not null)
        {
            if (user.Profile is not null)
                _context.UserProfiles.Remove(user.Profile);
            _context.Users.Remove(user);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
