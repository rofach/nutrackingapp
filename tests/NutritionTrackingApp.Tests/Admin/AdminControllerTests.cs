using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.Admin;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.Admin;

public class AdminControllerTests
{
    private readonly Mock<IAdminService> _serviceMock = new();

    [Fact]
    public async Task GetOverview_ReturnsOkWithPayload()
    {
        var expected = new AdminOverviewDto(
            DateTime.UtcNow,
            new AdminUsersOverviewDto(10, 2, 5, 4, 1),
            new AdminActivityOverviewDto(50, 10, 20, 5, 30, 10),
            new AdminAiUsageOverviewDto(15, 5, 14, 0, 1, 0, 0, 3000, 1500, 4500, 1200));

        _serviceMock.Setup(x => x.GetOverviewAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(expected));

        var controller = new AdminController(_serviceMock.Object);
        var actionResult = await controller.GetOverview(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(expected, ok.Value);
    }

    [Fact]
    public async Task DeleteUser_Success_ReturnsNoContent()
    {
        var userId = Guid.NewGuid();
        _serviceMock.Setup(x => x.DeleteUserAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var controller = new AdminController(_serviceMock.Object);
        var result = await controller.DeleteUser(userId, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task UpdateUserRole_NotFound_Returns404()
    {
        var userId = Guid.NewGuid();
        _serviceMock.Setup(x => x.UpdateUserRoleAsync(userId, It.IsAny<UpdateUserRoleDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AdminUserSummaryDto>(Error.NotFound("User.NotFound", "User was not found.")));

        var controller = new AdminController(_serviceMock.Object);
        var actionResult = await controller.UpdateUserRole(userId, new UpdateUserRoleDto(UserRole.Admin), CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(actionResult.Result);
    }
}
