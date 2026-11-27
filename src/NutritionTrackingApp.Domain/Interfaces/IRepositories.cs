using NutritionTrackingApp.Domain.Entities;

namespace NutritionTrackingApp.Domain.Interfaces;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Product?> GetByExternalIdAsync(string externalId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Product>> GetAllAsync(string? searchTerm = null, CancellationToken cancellationToken = default);
    Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default);
    Task<Product> UpdateAsync(Product product, CancellationToken cancellationToken = default);
    Task DeleteAsync(Product product, CancellationToken cancellationToken = default);
}

public interface IFoodDiaryRepository
{
    Task<FoodDiaryEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FoodDiaryEntry>> GetByDateRangeAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    Task<FoodDiaryEntry> AddAsync(FoodDiaryEntry entry, CancellationToken cancellationToken = default);
    Task<FoodDiaryEntry> UpdateAsync(FoodDiaryEntry entry, CancellationToken cancellationToken = default);
    Task DeleteAsync(FoodDiaryEntry entry, CancellationToken cancellationToken = default);
}
