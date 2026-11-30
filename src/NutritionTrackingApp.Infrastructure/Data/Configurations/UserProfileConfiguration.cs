using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Infrastructure.Data.Configurations;

public class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("UserProfiles");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.UserId)
            .IsRequired();

        builder.HasIndex(p => p.UserId)
            .IsUnique();

        builder.Property(p => p.Gender)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(p => p.ActivityLevel)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(p => p.Goal)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(p => p.DailyCalorieTarget)
            .IsRequired();

        builder.Property(p => p.IsDefaultCalorieTarget)
            .IsRequired();

        builder.Property(p => p.DietaryRestrictions)
            .HasConversion(CreateRestrictionsConverter())
            .HasMaxLength(500)
            .Metadata.SetValueComparer(CreateRestrictionsComparer());

        builder.Property(p => p.CreatedAt)
            .IsRequired();
    }

    internal static ValueConverter<List<DietaryRestriction>, string> CreateRestrictionsConverter() =>
        new(
            v => string.Join(',', v.Select(x => x.ToString())),
            v => string.IsNullOrWhiteSpace(v)
                ? new List<DietaryRestriction>()
                : v.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => Enum.Parse<DietaryRestriction>(s, true))
                    .ToList());

    internal static ValueComparer<List<DietaryRestriction>> CreateRestrictionsComparer() =>
        new(
            (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => c.ToList());
}
