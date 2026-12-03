using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NutritionTrackingApp.Domain.WaterTracking;

namespace NutritionTrackingApp.Infrastructure.Data.Configurations;

public class WaterIntakeEntryConfiguration : IEntityTypeConfiguration<WaterIntakeEntry>
{
    public void Configure(EntityTypeBuilder<WaterIntakeEntry> builder)
    {
        builder.ToTable("WaterIntakeEntries");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.UserId)
            .IsRequired();

        builder.Property(e => e.AmountMl)
            .IsRequired();

        builder.Property(e => e.Date)
            .IsRequired();

        builder.Property(e => e.ConsumedAt)
            .IsRequired();

        builder.Property(e => e.CreatedAt)
            .IsRequired();

        builder.HasIndex(e => e.Date);
        builder.HasIndex(e => e.UserId);
        builder.HasIndex(e => new { e.UserId, e.Date });
    }
}
