using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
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

        builder.HasIndex(p => p.Name);
        builder.HasIndex(p => p.CreatedByUserId);

        builder.HasIndex(p => p.ExternalId)
            .IsUnique()
            .HasFilter("[ExternalId] IS NOT NULL");

        builder.OwnsOne(p => p.Micronutrients);
    }
}
