using NutritionTrackingApp.Domain.WaterTracking;

namespace NutritionTrackingApp.Application.WaterTracking;

public record CreateWaterIntakeEntryDto(
    int? AmountMl = null,
    DateOnly? Date = null,
    DateTime? ConsumedAt = null,
    WaterPreset? Preset = null
);

public record GetDailyWaterProgressQueryDto(
    DateOnly Date,
    int DailyGoalMl = 2000
);

public record WaterIntakeEntryResponseDto(
    Guid Id,
    int AmountMl,
    DateOnly Date,
    DateTime ConsumedAt
);

public record DailyWaterProgressDto(
    DateOnly Date,
    IReadOnlyList<WaterIntakeEntryResponseDto> Entries,
    int TotalAmountMl,
    int DailyGoalMl,
    double ProgressPercent,
    int RemainingMl
);
