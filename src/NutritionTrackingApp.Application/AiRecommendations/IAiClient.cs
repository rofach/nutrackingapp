using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Application.AiRecommendations;

public interface IAiClient
{
    string ActiveProviderName { get; }

    Task<Result<AiCompletionResult>> GenerateChatCompletionAsync(
        AiCompletionRequest request,
        CancellationToken cancellationToken = default);
}
