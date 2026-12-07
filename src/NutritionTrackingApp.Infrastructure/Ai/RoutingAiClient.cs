using NutritionTrackingApp.Application.AiRecommendations;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Infrastructure.Ai;

public sealed class RoutingAiClient : IAiClient
{
    private readonly AzureOpenAiClient _azureClient;
    private readonly MockAiClient _mockClient;
    private readonly AiOptions _options;

    public RoutingAiClient(
        AzureOpenAiClient azureClient,
        MockAiClient mockClient,
        AiOptions options)
    {
        _azureClient = azureClient;
        _mockClient = mockClient;
        _options = options;
    }

    public string ActiveProviderName => ShouldUseAzure() ? "AzureOpenAI" : "Mock";

    public Task<Result<AiCompletionResult>> GenerateChatCompletionAsync(
        AiCompletionRequest request,
        CancellationToken cancellationToken = default)
    {
        return ShouldUseAzure()
            ? _azureClient.GenerateChatCompletionAsync(request, cancellationToken)
            : _mockClient.GenerateChatCompletionAsync(request, cancellationToken);
    }

    private bool ShouldUseAzure()
    {
        if (string.Equals(_options.Provider, "Mock", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(_options.Provider, "AzureOpenAI", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return _options.HasAzureCredentials;
    }
}
