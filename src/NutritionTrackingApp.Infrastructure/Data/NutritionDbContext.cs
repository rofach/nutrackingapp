using Microsoft.EntityFrameworkCore;
using NutritionTrackingApp.Domain.Entities;

namespace NutritionTrackingApp.Infrastructure.Data;

public class NutritionDbContext : DbContext
{
    public NutritionDbContext(DbContextOptions<NutritionDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<FoodDiaryEntry> FoodDiaryEntries => Set<FoodDiaryEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(200);
            entity.Property(p => p.ExternalId).HasMaxLength(200);
            entity.Property(p => p.Source).HasConversion<string>().HasMaxLength(32);
            entity.HasIndex(p => p.Name);
            entity.HasIndex(p => p.ExternalId);
            entity.OwnsOne(p => p.Micronutrients);
        });

        modelBuilder.Entity<FoodDiaryEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ProductName).IsRequired().HasMaxLength(200);
            entity.Property(e => e.MealType).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(e => e.Date);
        });
    }
}
