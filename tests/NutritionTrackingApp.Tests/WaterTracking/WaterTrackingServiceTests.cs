using System.Text.Json;
using Moq;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.WaterTracking;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.WaterTracking;

namespace NutritionTrackingApp.Tests.WaterTracking;

public class WaterTrackingServiceTests
{
    private static readonly DateOnly TestDate = new(2026, 12, 3);
    private static readonly Guid CurrentUserId = Guid.NewGuid();

    private readonly Mock<IWaterIntakeRepository> _repositoryMock = new();
    private readonly Mock<ICurrentUserService> _currentUserMock = new();
    private readonly WaterTrackingService _sut;

    public WaterTrackingServiceTests()
    {
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<WaterIntakeEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WaterIntakeEntry entry, CancellationToken _) => entry);

        _currentUserMock.SetupGet(u => u.IsAuthenticated).Returns(true);
        _currentUserMock.SetupGet(u => u.UserId).Returns(CurrentUserId);

        _sut = new WaterTrackingService(
            _repositoryMock.Object,
            new CreateWaterIntakeEntryDtoValidator(),
            new GetDailyWaterProgressQueryDtoValidator(),
            _currentUserMock.Object);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(250)]
    [InlineData(350)]
    [InlineData(500)]
    [InlineData(5000)]
    public async Task CreateEntryAsync_WithValidCustomAmount_PersistsOnceAndReturnsSuccess(int amountMl)
    {
        var consumedAt = new DateTime(2026, 12, 3, 10, 15, 0, DateTimeKind.Utc);
        var dto = new CreateWaterIntakeEntryDto(AmountMl: amountMl, Date: TestDate, ConsumedAt: consumedAt);

        var result = await _sut.CreateEntryAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        Assert.Equal(amountMl, result.Value.AmountMl);
        Assert.Equal(TestDate, result.Value.Date);
        Assert.Equal(consumedAt, result.Value.ConsumedAt);
        _repositoryMock.Verify(
            r => r.AddAsync(
                It.Is<WaterIntakeEntry>(e =>
                    e.UserId == CurrentUserId &&
                    e.AmountMl == amountMl &&
                    e.Date == TestDate &&
                    e.ConsumedAt == consumedAt),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(WaterPreset.Glass250Ml, 250)]
    [InlineData(WaterPreset.Bottle500Ml, 500)]
    public async Task CreateEntryAsync_WithPreset_ResolvesPresetAmountAndPersistsOnce(WaterPreset preset, int expectedAmountMl)
    {
        var dto = new CreateWaterIntakeEntryDto(Date: TestDate, Preset: preset);

        var result = await _sut.CreateEntryAsync(dto);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedAmountMl, result.Value.AmountMl);
        Assert.Equal(TestDate, result.Value.Date);
        _repositoryMock.Verify(
            r => r.AddAsync(
                It.Is<WaterIntakeEntry>(e =>
                    e.UserId == CurrentUserId &&
                    e.AmountMl == expectedAmountMl &&
                    e.Date == TestDate),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-250)]
    [InlineData(5001)]
    public async Task CreateEntryAsync_WithOutOfRangeAmountMl_ReturnsValidationErrorAndNeverPersists(int invalidAmountMl)
    {
        var dto = new CreateWaterIntakeEntryDto(AmountMl: invalidAmountMl, Date: TestDate);

        var result = await _sut.CreateEntryAsync(dto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(nameof(CreateWaterIntakeEntryDto.AmountMl), result.Error.Code);
        _repositoryMock.Verify(
            r => r.AddAsync(It.IsAny<WaterIntakeEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenEntryBelongsToCurrentUser_DeletesOnceAndReturnsSuccess()
    {
        var entry = new WaterIntakeEntry
        {
            Id = Guid.NewGuid(),
            UserId = CurrentUserId,
            AmountMl = 250,
            Date = TestDate
        };
        _repositoryMock
            .Setup(r => r.GetByIdAsync(entry.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var result = await _sut.DeleteEntryAsync(entry.Id);

        Assert.True(result.IsSuccess);
        _repositoryMock.Verify(
            r => r.DeleteAsync(entry, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenEntryDoesNotExist_ReturnsNotFoundAndNeverDeletes()
    {
        var missingId = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetByIdAsync(missingId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((WaterIntakeEntry?)null);

        var result = await _sut.DeleteEntryAsync(missingId);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("WaterIntakeEntryNotFound", result.Error.Code);
        _repositoryMock.Verify(
            r => r.DeleteAsync(It.IsAny<WaterIntakeEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenEntryBelongsToAnotherUser_ReturnsNotFoundAndNeverDeletes()
    {
        var otherUserEntry = new WaterIntakeEntry
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            AmountMl = 500,
            Date = TestDate
        };
        _repositoryMock
            .Setup(r => r.GetByIdAsync(otherUserEntry.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(otherUserEntry);

        var result = await _sut.DeleteEntryAsync(otherUserEntry.Id);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("WaterIntakeEntryNotFound", result.Error.Code);
        _repositoryMock.Verify(
            r => r.DeleteAsync(It.IsAny<WaterIntakeEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetDailyProgressAsync_WithLoggedEntries_CalculatesTotalPercentAndRemainingCorrectly()
    {
        var entries = new List<WaterIntakeEntry>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = CurrentUserId,
                AmountMl = 250,
                Date = TestDate,
                ConsumedAt = new DateTime(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc)
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = CurrentUserId,
                AmountMl = 500,
                Date = TestDate,
                ConsumedAt = new DateTime(2026, 12, 3, 12, 30, 0, DateTimeKind.Utc)
            }
        };
        _repositoryMock
            .Setup(r => r.GetByDateAsync(TestDate, CurrentUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);

        var result = await _sut.GetDailyProgressAsync(new GetDailyWaterProgressQueryDto(TestDate, 2000));

        Assert.True(result.IsSuccess);
        Assert.Equal(TestDate, result.Value.Date);
        Assert.Equal(2, result.Value.Entries.Count);
        Assert.Equal(750, result.Value.TotalAmountMl);
        Assert.Equal(2000, result.Value.DailyGoalMl);
        Assert.Equal(37.5, result.Value.ProgressPercent);
        Assert.Equal(1250, result.Value.RemainingMl);
    }

    [Fact]
    public async Task GetDailyProgressAsync_WhenIntakeExceedsGoal_ClampsRemainingMlToZero()
    {
        var entries = new List<WaterIntakeEntry>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = CurrentUserId,
                AmountMl = 2500,
                Date = TestDate,
                ConsumedAt = new DateTime(2026, 12, 3, 15, 0, 0, DateTimeKind.Utc)
            }
        };
        _repositoryMock
            .Setup(r => r.GetByDateAsync(TestDate, CurrentUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);

        var result = await _sut.GetDailyProgressAsync(new GetDailyWaterProgressQueryDto(TestDate, 2000));

        Assert.True(result.IsSuccess);
        Assert.Equal(2500, result.Value.TotalAmountMl);
        Assert.Equal(125.0, result.Value.ProgressPercent);
        Assert.Equal(0, result.Value.RemainingMl);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    [InlineData(20001)]
    public async Task GetDailyProgressAsync_WithInvalidDailyGoal_ReturnsValidationErrorAndNeverQueriesRepository(int invalidGoalMl)
    {
        var result = await _sut.GetDailyProgressAsync(new GetDailyWaterProgressQueryDto(TestDate, invalidGoalMl));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(nameof(GetDailyWaterProgressQueryDto.DailyGoalMl), result.Error.Code);
        _repositoryMock.Verify(
            r => r.GetByDateAsync(It.IsAny<DateOnly>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetDailyProgressAsync_WhenRepositoryReturnsUnspecifiedConsumedAt_ReturnsUtcWithoutShiftingTimeAndSerializesWithZSuffix()
    {
        var sqlServerConsumedAt = new DateTime(2026, 12, 3, 9, 30, 0, DateTimeKind.Unspecified);
        var entries = new List<WaterIntakeEntry>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = CurrentUserId,
                AmountMl = 250,
                Date = TestDate,
                ConsumedAt = sqlServerConsumedAt
            }
        };
        _repositoryMock
            .Setup(r => r.GetByDateAsync(TestDate, CurrentUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);

        var result = await _sut.GetDailyProgressAsync(new GetDailyWaterProgressQueryDto(TestDate, 2000));

        Assert.True(result.IsSuccess);
        var entryDto = Assert.Single(result.Value.Entries);
        Assert.Equal(DateTimeKind.Utc, entryDto.ConsumedAt.Kind);
        Assert.Equal(sqlServerConsumedAt.Ticks, entryDto.ConsumedAt.Ticks);
        Assert.Equal(new DateTime(2026, 12, 3, 9, 30, 0, DateTimeKind.Utc), entryDto.ConsumedAt);

        var json = JsonSerializer.Serialize(entryDto, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"consumedAt\":\"2026-12-03T09:30:00Z\"", json);
    }

    [Fact]
    public async Task CreateEntryAsync_WhenRepositoryReturnsUnspecifiedConsumedAt_ReturnsUtcWithoutShiftingTime()
    {
        var sqlServerConsumedAt = new DateTime(2026, 12, 3, 14, 45, 0, DateTimeKind.Unspecified);
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<WaterIntakeEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WaterIntakeEntry entry, CancellationToken _) => new WaterIntakeEntry
            {
                Id = entry.Id,
                UserId = entry.UserId,
                AmountMl = entry.AmountMl,
                Date = entry.Date,
                ConsumedAt = sqlServerConsumedAt
            });

        var result = await _sut.CreateEntryAsync(new CreateWaterIntakeEntryDto(
            AmountMl: 300,
            Date: TestDate,
            ConsumedAt: new DateTime(2026, 12, 3, 14, 45, 0, DateTimeKind.Utc)));

        Assert.True(result.IsSuccess);
        Assert.Equal(DateTimeKind.Utc, result.Value.ConsumedAt.Kind);
        Assert.Equal(sqlServerConsumedAt.Ticks, result.Value.ConsumedAt.Ticks);
    }

    [Fact]
    public async Task GetDailyProgressAsync_WhenRepositoryReturnsLocalConsumedAt_ConvertsToUtc()
    {
        var localConsumedAt = new DateTime(2026, 12, 3, 11, 30, 0, DateTimeKind.Local);
        var entries = new List<WaterIntakeEntry>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = CurrentUserId,
                AmountMl = 500,
                Date = TestDate,
                ConsumedAt = localConsumedAt
            }
        };
        _repositoryMock
            .Setup(r => r.GetByDateAsync(TestDate, CurrentUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);

        var result = await _sut.GetDailyProgressAsync(new GetDailyWaterProgressQueryDto(TestDate, 2000));

        Assert.True(result.IsSuccess);
        var entryDto = Assert.Single(result.Value.Entries);
        Assert.Equal(DateTimeKind.Utc, entryDto.ConsumedAt.Kind);
        Assert.Equal(localConsumedAt.ToUniversalTime(), entryDto.ConsumedAt);
    }
}
