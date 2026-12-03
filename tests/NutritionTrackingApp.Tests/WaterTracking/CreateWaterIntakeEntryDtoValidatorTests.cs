using NutritionTrackingApp.Application.WaterTracking;
using NutritionTrackingApp.Domain.WaterTracking;

namespace NutritionTrackingApp.Tests.WaterTracking;

public class CreateWaterIntakeEntryDtoValidatorTests
{
    private readonly CreateWaterIntakeEntryDtoValidator _validator = new();

    [Theory]
    [InlineData(1)]
    [InlineData(250)]
    [InlineData(500)]
    [InlineData(5000)]
    public void Validate_WithValidAmountMl_IsValid(int amountMl)
    {
        var dto = new CreateWaterIntakeEntryDto(AmountMl: amountMl, Date: new DateOnly(2026, 12, 3));

        var result = _validator.Validate(dto);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData(WaterPreset.Glass250Ml)]
    [InlineData(WaterPreset.Bottle500Ml)]
    public void Validate_WithValidPresetAndNullAmount_IsValid(WaterPreset preset)
    {
        var dto = new CreateWaterIntakeEntryDto(Preset: preset);

        var result = _validator.Validate(dto);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData(250, WaterPreset.Glass250Ml)]
    [InlineData(500, WaterPreset.Bottle500Ml)]
    public void Validate_WithMatchingAmountAndPreset_IsValid(int amountMl, WaterPreset preset)
    {
        var dto = new CreateWaterIntakeEntryDto(AmountMl: amountMl, Preset: preset);

        var result = _validator.Validate(dto);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-250)]
    [InlineData(5001)]
    public void Validate_WithOutOfBoundsAmountMl_ReturnsValidationErrorOnAmountMl(int invalidAmountMl)
    {
        var dto = new CreateWaterIntakeEntryDto(AmountMl: invalidAmountMl);

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateWaterIntakeEntryDto.AmountMl));
    }

    [Fact]
    public void Validate_WhenBothAmountMlAndPresetAreNull_ReturnsValidationErrorOnAmountMl()
    {
        var dto = new CreateWaterIntakeEntryDto();

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateWaterIntakeEntryDto.AmountMl));
    }

    [Fact]
    public void Validate_WithUndefinedPreset_ReturnsValidationErrorOnPreset()
    {
        var dto = new CreateWaterIntakeEntryDto(Preset: (WaterPreset)999);

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateWaterIntakeEntryDto.Preset));
    }

    [Fact]
    public void Validate_WithMismatchedAmountMlAndPreset_ReturnsValidationErrorOnAmountMl()
    {
        var dto = new CreateWaterIntakeEntryDto(AmountMl: 300, Preset: WaterPreset.Glass250Ml);

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateWaterIntakeEntryDto.AmountMl));
    }

    [Fact]
    public void Validate_WithDefaultDate_ReturnsValidationErrorOnDate()
    {
        var dto = new CreateWaterIntakeEntryDto(AmountMl: 250, Date: default(DateOnly));

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateWaterIntakeEntryDto.Date));
    }
}
