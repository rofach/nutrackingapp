using Microsoft.EntityFrameworkCore;
using Moq;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.WaterTracking;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.WaterTracking;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.WaterTracking;

namespace NutritionTrackingApp.Tests.WaterTracking;

public class WaterTrackingIntegrationTests : IDisposable
{
    private static readonly DateOnly LogDate = new(2026, 12, 3);

    private readonly NutritionDbContext _context;
    private readonly WaterIntakeRepository _repository;
    private readonly Guid _userId = Guid.NewGuid();
    private readonly WaterTrackingService _waterTrackingService;

    public WaterTrackingIntegrationTests()
    {
        var options = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new NutritionDbContext(options);
        _repository = new WaterIntakeRepository(_context);

        _waterTrackingService = CreateServiceForUser(_userId);
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }

    [Fact]
    public async Task AddAndDeleteEntries_WithPresetsAndCustomVolume_UpdatesDailyTotalProgressImmediately()
    {
        var initialProgress = await _waterTrackingService.GetDailyProgressAsync(
            new GetDailyWaterProgressQueryDto(LogDate, 2000));

        Assert.True(initialProgress.IsSuccess);
        Assert.Equal(0, initialProgress.Value.TotalAmountMl);
        Assert.Equal(0.0, initialProgress.Value.ProgressPercent);
        Assert.Equal(2000, initialProgress.Value.RemainingMl);
        Assert.Empty(initialProgress.Value.Entries);

        var addGlassResult = await _waterTrackingService.CreateEntryAsync(
            new CreateWaterIntakeEntryDto(
                Date: LogDate,
                ConsumedAt: new DateTime(2026, 12, 3, 8, 30, 0, DateTimeKind.Utc),
                Preset: WaterPreset.Glass250Ml));

        Assert.True(addGlassResult.IsSuccess);
        Assert.Equal(250, addGlassResult.Value.AmountMl);

        var progressAfterGlass = await _waterTrackingService.GetDailyProgressAsync(
            new GetDailyWaterProgressQueryDto(LogDate, 2000));

        Assert.True(progressAfterGlass.IsSuccess);
        Assert.Equal(250, progressAfterGlass.Value.TotalAmountMl);
        Assert.Equal(12.5, progressAfterGlass.Value.ProgressPercent);
        Assert.Equal(1750, progressAfterGlass.Value.RemainingMl);
        Assert.Single(progressAfterGlass.Value.Entries);

        var addBottleResult = await _waterTrackingService.CreateEntryAsync(
            new CreateWaterIntakeEntryDto(
                Date: LogDate,
                ConsumedAt: new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc),
                Preset: WaterPreset.Bottle500Ml));

        Assert.True(addBottleResult.IsSuccess);
        Assert.Equal(500, addBottleResult.Value.AmountMl);

        var progressAfterBottle = await _waterTrackingService.GetDailyProgressAsync(
            new GetDailyWaterProgressQueryDto(LogDate, 2000));

        Assert.True(progressAfterBottle.IsSuccess);
        Assert.Equal(750, progressAfterBottle.Value.TotalAmountMl);
        Assert.Equal(37.5, progressAfterBottle.Value.ProgressPercent);
        Assert.Equal(1250, progressAfterBottle.Value.RemainingMl);
        Assert.Equal(2, progressAfterBottle.Value.Entries.Count);

        var addCustomResult = await _waterTrackingService.CreateEntryAsync(
            new CreateWaterIntakeEntryDto(
                AmountMl: 350,
                Date: LogDate,
                ConsumedAt: new DateTime(2026, 12, 3, 15, 0, 0, DateTimeKind.Utc)));

        Assert.True(addCustomResult.IsSuccess);

        var progressAfterCustom = await _waterTrackingService.GetDailyProgressAsync(
            new GetDailyWaterProgressQueryDto(LogDate, 2000));

        Assert.True(progressAfterCustom.IsSuccess);
        Assert.Equal(1100, progressAfterCustom.Value.TotalAmountMl);
        Assert.Equal(55.0, progressAfterCustom.Value.ProgressPercent);
        Assert.Equal(900, progressAfterCustom.Value.RemainingMl);
        Assert.Equal(3, progressAfterCustom.Value.Entries.Count);

        var deleteResult = await _waterTrackingService.DeleteEntryAsync(addGlassResult.Value.Id);
        Assert.True(deleteResult.IsSuccess);

        var deletedInDb = await _context.WaterIntakeEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == addGlassResult.Value.Id);
        Assert.Null(deletedInDb);

        var progressAfterDelete = await _waterTrackingService.GetDailyProgressAsync(
            new GetDailyWaterProgressQueryDto(LogDate, 2000));

        Assert.True(progressAfterDelete.IsSuccess);
        Assert.Equal(850, progressAfterDelete.Value.TotalAmountMl);
        Assert.Equal(42.5, progressAfterDelete.Value.ProgressPercent);
        Assert.Equal(1150, progressAfterDelete.Value.RemainingMl);
        Assert.Equal(2, progressAfterDelete.Value.Entries.Count);
    }

    [Fact]
    public async Task CrossUserAccess_IsolatesDailyProgressAndPreventsDeletingAnotherUsersEntry()
    {
        var entryForFirstUser = await _waterTrackingService.CreateEntryAsync(
            new CreateWaterIntakeEntryDto(AmountMl: 500, Date: LogDate));
        Assert.True(entryForFirstUser.IsSuccess);

        var secondUserService = CreateServiceForUser(Guid.NewGuid());

        var secondUserProgress = await secondUserService.GetDailyProgressAsync(
            new GetDailyWaterProgressQueryDto(LogDate, 2000));
        Assert.True(secondUserProgress.IsSuccess);
        Assert.Equal(0, secondUserProgress.Value.TotalAmountMl);
        Assert.Empty(secondUserProgress.Value.Entries);

        var foreignDeleteResult = await secondUserService.DeleteEntryAsync(entryForFirstUser.Value.Id);
        Assert.True(foreignDeleteResult.IsFailure);
        Assert.Equal(ErrorType.NotFound, foreignDeleteResult.Error.Type);

        var firstUserProgress = await _waterTrackingService.GetDailyProgressAsync(
            new GetDailyWaterProgressQueryDto(LogDate, 2000));
        Assert.True(firstUserProgress.IsSuccess);
        Assert.Equal(500, firstUserProgress.Value.TotalAmountMl);
    }

    private WaterTrackingService CreateServiceForUser(Guid userId)
    {
        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.SetupGet(u => u.IsAuthenticated).Returns(true);
        currentUserMock.SetupGet(u => u.UserId).Returns(userId);

        return new WaterTrackingService(
            _repository,
            new CreateWaterIntakeEntryDtoValidator(),
            new GetDailyWaterProgressQueryDtoValidator(),
            currentUserMock.Object);
    }
}
