using Microsoft.Extensions.Caching.Distributed;
using Moq;
using NutritionTrackingApp.Application.Admin;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Domain.Admin;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Tests.Admin;

public class AdminServiceTests
{
    private readonly Mock<IAdminRepository> _adminRepositoryMock = new();
    private readonly Mock<IUserRepository> _userRepositoryMock = new();
    private readonly Mock<ICurrentUserService> _currentUserMock = new();
    private readonly Mock<IDistributedCache> _cacheMock = new();
    private readonly AdminUsersQueryDtoValidator _queryValidator = new();
    private readonly UpdateUserRoleDtoValidator _roleValidator = new();
    private readonly Guid _adminId = Guid.NewGuid();

    public AdminServiceTests()
    {
        _currentUserMock.SetupGet(x => x.IsAuthenticated).Returns(true);
        _currentUserMock.SetupGet(x => x.UserId).Returns(_adminId);
        _currentUserMock.SetupGet(x => x.Role).Returns(UserRole.Admin);
    }

    private AdminService CreateService() =>
        new(
            _adminRepositoryMock.Object,
            _userRepositoryMock.Object,
            _currentUserMock.Object,
            _cacheMock.Object,
            _queryValidator,
            _roleValidator);

    [Fact]
    public async Task GetOverviewAsync_ReturnsMappedOverview()
    {
        _adminRepositoryMock
            .Setup(x => x.GetOverviewAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdminOverviewSnapshot(
                TotalUsers: 12,
                NewUsersLast7Days: 3,
                NewUsersLast30Days: 8,
                ActiveUsersLast7Days: 6,
                AdminsCount: 1,
                TotalFoodDiaryEntries: 100,
                FoodDiaryEntriesLast7Days: 25,
                TotalWaterEntries: 60,
                TotalWeightEntries: 14,
                TotalLocalProducts: 40,
                TotalExternalCachedProducts: 15,
                TotalAiRequests: 30,
                AiRequestsLast7Days: 12,
                AzureOpenAiRequests: 25,
                MockAiRequests: 2,
                BlockedInjectionRequests: 3,
                CriticalDeficitBlockedRequests: 1,
                FailedAiRequests: 0,
                TotalPromptTokens: 10000,
                TotalCompletionTokens: 5000,
                TotalTokens: 15000,
                TokensLast7Days: 6000));

        var result = await CreateService().GetOverviewAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(12, result.Value.Users.Total);
        Assert.Equal(6, result.Value.Users.ActiveLast7Days);
        Assert.Equal(100, result.Value.Activity.TotalFoodDiaryEntries);
        Assert.Equal(30, result.Value.AiUsage.TotalRequests);
        Assert.Equal(3, result.Value.AiUsage.BlockedInjectionRequests);
        Assert.Equal(15000, result.Value.AiUsage.TotalTokens);
    }

    [Fact]
    public async Task GetUsersAsync_InvalidPageSize_ReturnsValidationError()
    {
        var result = await CreateService().GetUsersAsync(new AdminUsersQueryDto(Page: 1, PageSize: 200));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task UpdateUserRoleAsync_SelfDemotion_ReturnsValidationError()
    {
        var result = await CreateService().UpdateUserRoleAsync(_adminId, new UpdateUserRoleDto(UserRole.User));

        Assert.True(result.IsFailure);
        Assert.Equal("Admin.SelfRoleChangeNotAllowed", result.Error.Code);
    }

    [Fact]
    public async Task UpdateUserRoleAsync_LastAdminDemotion_ReturnsValidationError()
    {
        var otherAdminId = Guid.NewGuid();
        _userRepositoryMock
            .Setup(x => x.GetByIdAsync(otherAdminId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = otherAdminId, Email = "a@b.com", Role = UserRole.Admin });
        _adminRepositoryMock
            .Setup(x => x.CountAdminsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var result = await CreateService().UpdateUserRoleAsync(otherAdminId, new UpdateUserRoleDto(UserRole.User));

        Assert.True(result.IsFailure);
        Assert.Equal("Admin.LastAdminProtected", result.Error.Code);
    }

    [Fact]
    public async Task UpdateUserRoleAsync_ValidPromotion_UpdatesRoleAndReturnsSummary()
    {
        var targetId = Guid.NewGuid();
        var user = new User { Id = targetId, Email = "user@example.com", Role = UserRole.User };
        _userRepositoryMock
            .Setup(x => x.GetByIdAsync(targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _userRepositoryMock
            .Setup(x => x.UpdateAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _adminRepositoryMock
            .Setup(x => x.GetUserSummaryByIdAsync(targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdminUserSnapshot(
                targetId, "user@example.com", "User", UserRole.Admin, "Google",
                DateTime.UtcNow, null, 0, 0, 0, 2, 500));

        var result = await CreateService().UpdateUserRoleAsync(targetId, new UpdateUserRoleDto(UserRole.Admin));

        Assert.True(result.IsSuccess);
        Assert.Equal(UserRole.Admin, result.Value.Role);
        Assert.Equal(UserRole.Admin, user.Role);
    }

    [Fact]
    public async Task DeleteUserAsync_SelfDelete_ReturnsValidationError()
    {
        var result = await CreateService().DeleteUserAsync(_adminId);

        Assert.True(result.IsFailure);
        Assert.Equal("Admin.SelfDeleteNotAllowed", result.Error.Code);
        _userRepositoryMock.Verify(x => x.DeleteAccountDataAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteUserAsync_NonAdminUser_DeletesAccountData()
    {
        var targetId = Guid.NewGuid();
        _userRepositoryMock
            .Setup(x => x.GetByIdAsync(targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = targetId, Email = "smoketest@example.com", Role = UserRole.User });

        var result = await CreateService().DeleteUserAsync(targetId);

        Assert.True(result.IsSuccess);
        _userRepositoryMock.Verify(x => x.DeleteAccountDataAsync(targetId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("romanfarri@gmail.com", "romanfarri@gmail.com", true)]
    [InlineData("admin@a.com, ROMANFARRI@GMAIL.COM ; other@b.com", "romanfarri@gmail.com", true)]
    [InlineData("admin@a.com", "user@a.com", false)]
    [InlineData("", "romanfarri@gmail.com", false)]
    public void AuthOptions_IsAdminEmail_MatchesCaseInsensitively(string configured, string email, bool expected)
    {
        var options = new AuthOptions { AdminEmails = configured };

        Assert.Equal(expected, options.IsAdminEmail(email));
    }
}
