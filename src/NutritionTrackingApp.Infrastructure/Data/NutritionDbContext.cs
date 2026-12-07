using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Admin;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.WaterTracking;

namespace NutritionTrackingApp.Infrastructure.Data;

public class NutritionDbContext : DbContext
{
    public NutritionDbContext(DbContextOptions<NutritionDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<FoodDiaryEntry> FoodDiaryEntries => Set<FoodDiaryEntry>();
    public DbSet<WaterIntakeEntry> WaterIntakeEntries => Set<WaterIntakeEntry>();
    public DbSet<WeightEntry> WeightEntries => Set<WeightEntry>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NutritionDbContext).Assembly);
    }
}
