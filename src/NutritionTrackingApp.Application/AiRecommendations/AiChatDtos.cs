using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.AiRecommendations;

public record AiChatHistoryItemDto(
    string Role,
    string Content);

public record AiChatRequestDto(
    string Message,
    IReadOnlyList<AiChatHistoryItemDto>? History = null,
    bool IncludeUserContext = true,
    int ContextDays = 7);

public record AiNutritionContextSummaryDto(
    string Provider,
    int ContextDays,
    NutritionGoal? Goal,
    double DailyCalorieTarget,
    double AverageDailyCalories,
    double? BmrCalories,
    MetabolicStatus MetabolicStatus,
    bool WeightLossAdviceBlocked,
    string? WarningMessage,
    double? LatestWeightKg,
    double? WeightChangeKg,
    IReadOnlyList<DietaryRestriction> DietaryRestrictions);

public record AiChatResponseDto(
    string Reply,
    string Provider,
    DateTime GeneratedAtUtc,
    MetabolicStatus MetabolicStatus,
    bool WeightLossAdviceBlocked,
    bool PromptInjectionDetected,
    string? WarningMessage,
    AiNutritionContextSummaryDto Context);

public record AiCompletionMessage(
    string Role,
    string Content);

public record AiCompletionRequest(
    string SystemPrompt,
    IReadOnlyList<AiCompletionMessage> Messages,
    AiNutritionContextSummaryDto? Context = null,
    double Temperature = 0.4,
    int MaxTokens = 800,
    Func<string, bool, CancellationToken, Task<string>>? SearchProductsTool = null);

public record AiCompletionResult(
    string Content,
    string Provider,
    int PromptTokens = 0,
    int CompletionTokens = 0,
    int TotalTokens = 0);
