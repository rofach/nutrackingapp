using Moq;
using NutritionTrackingApp.Application.Analytics;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Tests.Analytics;

public class WeightTrackingServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly Mock<IWeightRepository> _weightRepositoryMock = new();
    private readonly Mock<ICurrentUserService> _currentUserMock = new();
    private readonly WeightTrackingService _sut;

    public WeightTrackingServiceTests()
    {
        _currentUserMock.Setup(u => u.IsAuthenticated).Returns(true);
        _currentUserMock.Setup(u => u.UserId).Returns(UserId);

        _sut = new WeightTrackingService(
            _weightRepositoryMock.Object,
            _currentUserMock.Object,
            new CreateWeightEntryDtoValidator(),
            new GetWeightDynamicsQueryDtoValidator());
    }

    [Fact]
    public async Task CreateEntryAsync_WithValidDto_PersistsEntryOnceAndReturnsDto()
    {
        var date = new DateOnly(2026, 12, 5);
        _weightRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<WeightEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WeightEntry entry, CancellationToken _) => entry);

        var result = await _sut.CreateEntryAsync(new CreateWeightEntryDto(74.56, date, "  Morning  "));

        Assert.True(result.IsSuccess);
        Assert.Equal(74.56, result.Value.WeightKg);
        Assert.Equal(date, result.Value.Date);
        Assert.Equal("Morning", result.Value.Note);
        _weightRepositoryMock.Verify(
            r => r.AddAsync(It.Is<WeightEntry>(e => e.UserId == UserId && e.Date == date && e.WeightKg == 74.56), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateEntryAsync_WithInvalidWeight_ReturnsValidationFailureWithoutPersisting()
    {
        var result = await _sut.CreateEntryAsync(new CreateWeightEntryDto(15.0, new DateOnly(2026, 12, 5)));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        _weightRepositoryMock.Verify(
            r => r.AddAsync(It.IsAny<WeightEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenOwnedByCurrentUser_DeletesEntryAndSucceeds()
    {
        var entry = new WeightEntry { UserId = UserId, Date = new DateOnly(2026, 12, 5), WeightKg = 75.0 };
        _weightRepositoryMock
            .Setup(r => r.GetByIdAsync(entry.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var result = await _sut.DeleteEntryAsync(entry.Id);

        Assert.True(result.IsSuccess);
        _weightRepositoryMock.Verify(r => r.DeleteAsync(entry, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenEntryBelongsToAnotherUser_ReturnsNotFound()
    {
        var entry = new WeightEntry { UserId = Guid.NewGuid(), Date = new DateOnly(2026, 12, 5), WeightKg = 75.0 };
        _weightRepositoryMock
            .Setup(r => r.GetByIdAsync(entry.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var result = await _sut.DeleteEntryAsync(entry.Id);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        _weightRepositoryMock.Verify(r => r.DeleteAsync(It.IsAny<WeightEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenEntryDoesNotExist_ReturnsNotFound()
    {
        var missingId = Guid.NewGuid();
        _weightRepositoryMock
            .Setup(r => r.GetByIdAsync(missingId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((WeightEntry?)null);

        var result = await _sut.DeleteEntryAsync(missingId);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task GetWeightDynamicsAsync_WithEntriesInRange_ReturnsOrderedSeriesAndSummaryStats()
    {
        var start = new DateOnly(2026, 11, 1);
        var end = new DateOnly(2026, 12, 5);
        IReadOnlyList<WeightEntry> entries =
        [
            new WeightEntry { UserId = UserId, Date = new DateOnly(2026, 12, 5), WeightKg = 74.0 },
            new WeightEntry { UserId = UserId, Date = new DateOnly(2026, 11, 10), WeightKg = 76.0 },
            new WeightEntry { UserId = UserId, Date = new DateOnly(2026, 11, 20), WeightKg = 75.0 }
        ];
        _weightRepositoryMock
            .Setup(r => r.GetByDateRangeAsync(UserId, start, end, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);

        var result = await _sut.GetWeightDynamicsAsync(new GetWeightDynamicsQueryDto(start, end));

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.TotalEntries);
        Assert.Equal(76.0, result.Value.StartWeightKg);
        Assert.Equal(74.0, result.Value.LatestWeightKg);
        Assert.Equal(-2.0, result.Value.WeightChangeKg);
        Assert.Equal(74.0, result.Value.MinWeightKg);
        Assert.Equal(76.0, result.Value.MaxWeightKg);
        Assert.Equal(75.0, result.Value.AverageWeightKg);
        Assert.Equal(new DateOnly(2026, 11, 10), result.Value.Entries[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 5), result.Value.Entries[2].Date);
    }

    [Fact]
    public async Task GetWeightDynamicsAsync_WhenStartDateGreaterThanEndDate_ReturnsValidationFailure()
    {
        var result = await _sut.GetWeightDynamicsAsync(
            new GetWeightDynamicsQueryDto(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 1)));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        _weightRepositoryMock.Verify(
            r => r.GetByDateRangeAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
