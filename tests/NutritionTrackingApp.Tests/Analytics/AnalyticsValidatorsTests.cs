using NutritionTrackingApp.Application.Analytics;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Tests.Analytics;

public class AnalyticsValidatorsTests
{
    private readonly CreateWeightEntryDtoValidator _createWeightValidator = new();
    private readonly GetWeightDynamicsQueryDtoValidator _weightQueryValidator = new();
    private readonly GetDailyReportQueryDtoValidator _dailyReportValidator = new();
    private readonly GetPeriodReportQueryDtoValidator _periodReportValidator = new();

    [Theory]
    [InlineData(AnthropometryConstants.MinWeightKg)]
    [InlineData(75.5)]
    [InlineData(AnthropometryConstants.MaxWeightKg)]
    public void CreateWeightEntryValidator_WithValidWeight_Passes(double weightKg)
    {
        var dto = new CreateWeightEntryDto(weightKg, new DateOnly(2026, 12, 5), "Morning weigh-in");

        var result = _createWeightValidator.Validate(dto);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(19.9)]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(400.1)]
    public void CreateWeightEntryValidator_WithOutOfBoundsWeight_Fails(double weightKg)
    {
        var dto = new CreateWeightEntryDto(weightKg, new DateOnly(2026, 12, 5));

        var result = _createWeightValidator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateWeightEntryDto.WeightKg));
    }

    [Fact]
    public void CreateWeightEntryValidator_WithNoteExactly500Chars_Passes()
    {
        var dto = new CreateWeightEntryDto(72.0, new DateOnly(2026, 12, 5), new string('a', 500));

        var result = _createWeightValidator.Validate(dto);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void CreateWeightEntryValidator_WithNoteExceeding500Chars_Fails()
    {
        var dto = new CreateWeightEntryDto(72.0, new DateOnly(2026, 12, 5), new string('a', 501));

        var result = _createWeightValidator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateWeightEntryDto.Note));
    }

    [Fact]
    public void GetWeightDynamicsQueryValidator_WhenStartDateGreaterThanEndDate_Fails()
    {
        var query = new GetWeightDynamicsQueryDto(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 1));

        var result = _weightQueryValidator.Validate(query);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetWeightDynamicsQueryDto.StartDate));
    }

    [Fact]
    public void GetPeriodReportQueryValidator_WhenStartDateGreaterThanEndDate_Fails()
    {
        var query = new GetPeriodReportQueryDto(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 1));

        var result = _periodReportValidator.Validate(query);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetPeriodReportQueryDto.StartDate));
    }

    [Fact]
    public void GetPeriodReportQueryValidator_WhenRangeExceeds366Days_Fails()
    {
        var query = new GetPeriodReportQueryDto(new DateOnly(2025, 1, 1), new DateOnly(2026, 1, 2));

        var result = _periodReportValidator.Validate(query);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetPeriodReportQueryDto.EndDate));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    [InlineData(20001)]
    public void GetDailyReportQueryValidator_WithInvalidWaterGoal_Fails(int dailyWaterGoalMl)
    {
        var query = new GetDailyReportQueryDto(new DateOnly(2026, 12, 5), dailyWaterGoalMl);

        var result = _dailyReportValidator.Validate(query);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetDailyReportQueryDto.DailyWaterGoalMl));
    }
}
