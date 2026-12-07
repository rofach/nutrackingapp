using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NutritionTrackingApp.Api.Controllers;
using NutritionTrackingApp.Application.AiRecommendations;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Tests.AiRecommendations;

public class AiRecommendationsControllerTests
{
    private readonly Mock<IAiRecommendationService> _serviceMock = new();
    private readonly AiRecommendationsController _controller;

    public AiRecommendationsControllerTests()
    {
        _controller = new AiRecommendationsController(_serviceMock.Object);
    }

    [Fact]
    public async Task GetContext_Success_ReturnsOk()
    {
        var summary = new AiNutritionContextSummaryDto(
            "Mock", 7, null, 2000, 1800, 1600, MetabolicStatus.WithinNorm, false, null, 72.5, -0.5, []);
        _serviceMock
            .Setup(x => x.GetContextSummaryAsync(7, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(summary));

        var actionResult = await _controller.GetContext(7, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(summary, ok.Value);
    }

    [Fact]
    public async Task Chat_ServiceUnavailable_Returns503()
    {
        _serviceMock
            .Setup(x => x.ChatAsync(It.IsAny<AiChatRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AiChatResponseDto>(
                Error.ServiceUnavailable("Ai.ServiceUnavailable", "Unavailable")));

        var actionResult = await _controller.Chat(new AiChatRequestDto("Hi"), CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, objectResult.StatusCode);
    }

    [Fact]
    public async Task Chat_ValidationError_Returns400()
    {
        _serviceMock
            .Setup(x => x.ChatAsync(It.IsAny<AiChatRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AiChatResponseDto>(
                Error.Validation("Message", "Message is required.")));

        var actionResult = await _controller.Chat(new AiChatRequestDto(""), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(actionResult.Result);
    }
}
