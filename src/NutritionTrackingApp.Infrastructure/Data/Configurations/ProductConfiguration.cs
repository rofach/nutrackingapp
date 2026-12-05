using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NutritionTrackingApp.Domain.Entities;

namespace NutritionTrackingApp.Infrastructure.Data.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(p => p.Category)
            .HasMaxLength(100);

        builder.Property(p => p.ExternalId)
            .HasMaxLength(200);

        builder.Property(p => p.Source)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(p => p.CreatedAt)
            .IsRequired();

        builder.Property(p => p.RestrictedFor)
            .HasConversion(UserProfileConfiguration.CreateRestrictionsConverter())
            .HasMaxLength(500)
            .Metadata.SetValueComparer(UserProfileConfiguration.CreateRestrictionsComparer());

        builder.Property(p => p.Brand)
            .HasMaxLength(200);

        builder.Property(p => p.IngredientsText)
            .HasMaxLength(4000);

        builder.Property(p => p.Allergens)
            .HasConversion(CreateStringListConverter())
            .HasMaxLength(1000)
            .Metadata.SetValueComparer(CreateStringListComparer());

        builder.Property(p => p.Traces)
            .HasConversion(CreateStringListConverter())
            .HasMaxLength(1000)
            .Metadata.SetValueComparer(CreateStringListComparer());

        builder.Property(p => p.ImageUrl)
            .HasMaxLength(1000);

        builder.HasIndex(p => p.Name);
        builder.HasIndex(p => p.CreatedByUserId);

        builder.HasIndex(p => p.ExternalId)
            .IsUnique()
            .HasFilter("[ExternalId] IS NOT NULL");

        builder.OwnsOne(p => p.Micronutrients);
    }

    private static ValueConverter<List<string>, string> CreateStringListConverter() =>
        new(
            v => string.Join(',', v.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())),
            v => string.IsNullOrWhiteSpace(v)
                ? new List<string>()
                : v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList());

    private static ValueComparer<List<string>> CreateStringListComparer() =>
        new(
            (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode(StringComparison.OrdinalIgnoreCase))),
            c => c.ToList());
}
