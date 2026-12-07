using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using NutritionTrackingApp.Application.AiRecommendations;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Infrastructure.Ai;

namespace NutritionTrackingApp.Tests.AiRecommendations;

public class AzureOpenAiClientTests
{
    [Fact]
    public async Task GenerateChatCompletionAsync_MissingCredentials_ReturnsServiceUnavailable()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            throw new InvalidOperationException("HTTP call should not be attempted."));
        var client = new AzureOpenAiClient(
            new HttpClient(handler),
            new AiOptions(),
            NullLogger<AzureOpenAiClient>.Instance);

        var result = await client.GenerateChatCompletionAsync(
            new AiCompletionRequest("sys", [new AiCompletionMessage("user", "hi")]));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.ServiceUnavailable, result.Error.Type);
        Assert.Equal("Ai.ServiceUnavailable", result.Error.Code);
    }

    [Fact]
    public async Task GenerateChatCompletionAsync_ValidResponse_SendsAzureOpenAiFormatAndParsesContent()
    {
        Uri? requestedUri = null;
        string? apiKeyHeader = null;

        var handler = new StubHttpMessageHandler((request, _) =>
        {
            requestedUri = request.RequestUri;
            apiKeyHeader = request.Headers.TryGetValues("api-key", out var values)
                ? values.FirstOrDefault()
                : null;

            const string responseJson = """
                {
                  "choices": [
                    {
                      "message": {
                        "role": "assistant",
                        "content": "Рекомендація: додайте порцію овочів і курки."
                      }
                    }
                  ]
                }
                """;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            });
        });

        var options = new AiOptions
        {
            Provider = "AzureOpenAI",
            Endpoint = "https://my-resource.openai.azure.com/",
            DeploymentName = "gpt-4o-mini",
            ApiKey = "secret-key-123",
            ApiVersion = "2024-10-21"
        };

        var client = new AzureOpenAiClient(
            new HttpClient(handler),
            options,
            NullLogger<AzureOpenAiClient>.Instance);

        var result = await client.GenerateChatCompletionAsync(
            new AiCompletionRequest("system prompt", [new AiCompletionMessage("user", "Привіт")]));

        Assert.True(result.IsSuccess);
        Assert.Equal("AzureOpenAI", result.Value.Provider);
        Assert.Equal("Рекомендація: додайте порцію овочів і курки.", result.Value.Content);
        Assert.Equal(
            "https://my-resource.openai.azure.com/openai/deployments/gpt-4o-mini/chat/completions?api-version=2024-10-21",
            requestedUri?.ToString());
        Assert.Equal("secret-key-123", apiKeyHeader);
    }

    [Fact]
    public async Task GenerateChatCompletionAsync_UpstreamErrorOrTimeout_ReturnsServiceUnavailable()
    {
        var errorHandler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("Upstream failure")
            }));

        var options = new AiOptions
        {
            Endpoint = "https://my-resource.openai.azure.com",
            DeploymentName = "gpt-4o-mini",
            ApiKey = "secret-key-123"
        };

        var client = new AzureOpenAiClient(
            new HttpClient(errorHandler),
            options,
            NullLogger<AzureOpenAiClient>.Instance);

        var errorResult = await client.GenerateChatCompletionAsync(
            new AiCompletionRequest("sys", [new AiCompletionMessage("user", "hi")]));

        Assert.True(errorResult.IsFailure);
        Assert.Equal(ErrorType.ServiceUnavailable, errorResult.Error.Type);

        var timeoutHandler = new StubHttpMessageHandler((_, _) =>
            throw new TaskCanceledException("Simulated timeout"));
        var timeoutClient = new AzureOpenAiClient(
            new HttpClient(timeoutHandler),
            options,
            NullLogger<AzureOpenAiClient>.Instance);

        var timeoutResult = await timeoutClient.GenerateChatCompletionAsync(
            new AiCompletionRequest("sys", [new AiCompletionMessage("user", "hi")]));

        Assert.True(timeoutResult.IsFailure);
        Assert.Equal(ErrorType.ServiceUnavailable, timeoutResult.Error.Type);
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => handler(request, cancellationToken);
    }
}
