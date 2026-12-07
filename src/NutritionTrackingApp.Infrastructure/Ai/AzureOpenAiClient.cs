using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using NutritionTrackingApp.Application.AiRecommendations;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Infrastructure.Ai;

public sealed class AzureOpenAiClient
{
    private const string UnavailableErrorCode = "Ai.ServiceUnavailable";
    private const string SearchProductsToolName = "search_products";
    private const int MaxToolCallRounds = 2;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly IReadOnlyList<AzureToolDefinition> ReadOnlyTools =
    [
        new(
            Type: "function",
            Function: new AzureToolFunction(
                Name: SearchProductsToolName,
                Description: "Search the NutriFlow product catalog (and optionally OpenFoodFacts) for real products and their calories/macros per 100g. Read-only; automatically excludes products violating the user's dietary restrictions.",
                Parameters: new
                {
                    type = "object",
                    properties = new
                    {
                        query = new
                        {
                            type = "string",
                            description = "Product name or keyword to search (e.g. 'гречка', 'куряче філе', 'йогурт')"
                        },
                        includeExternal = new
                        {
                            type = "boolean",
                            description = "Set true to also search OpenFoodFacts if local catalog results may be insufficient (default false)"
                        }
                    },
                    required = new[] { "query" }
                }))
    ];

    private readonly HttpClient _httpClient;
    private readonly AiOptions _options;
    private readonly ILogger<AzureOpenAiClient> _logger;

    public AzureOpenAiClient(
        HttpClient httpClient,
        AiOptions options,
        ILogger<AzureOpenAiClient> logger)
    {
        _httpClient = httpClient;
        _options = options;
        _logger = logger;
    }

    public async Task<Result<AiCompletionResult>> GenerateChatCompletionAsync(
        AiCompletionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_options.HasAzureCredentials)
        {
            return Result.Failure<AiCompletionResult>(
                Error.ServiceUnavailable(UnavailableErrorCode, "Azure OpenAI is not configured."));
        }

        var requestUri = BuildChatCompletionsUri();
        var messages = new List<AzureChatMessage>(request.Messages.Count + 1)
        {
            new("system", request.SystemPrompt)
        };

        foreach (var msg in request.Messages)
        {
            messages.Add(new AzureChatMessage(msg.Role, msg.Content));
        }

        var toolsEnabled = request.SearchProductsTool is not null;
        var totalPromptTokens = 0;
        var totalCompletionTokens = 0;
        var totalTokens = 0;

        try
        {
            for (var round = 0; round <= MaxToolCallRounds; round++)
            {
                var allowToolsThisRound = toolsEnabled && round < MaxToolCallRounds;
                var payload = new AzureChatCompletionRequest(
                    Messages: messages,
                    Temperature: request.Temperature,
                    MaxTokens: request.MaxTokens,
                    Tools: allowToolsThisRound ? ReadOnlyTools : null,
                    ToolChoice: allowToolsThisRound ? "auto" : null);

                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUri)
                {
                    Content = JsonContent.Create(payload, options: JsonOptions)
                };
                httpRequest.Headers.Add("api-key", _options.ApiKey);

                using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    _logger.LogWarning(
                        "Azure OpenAI returned non-success status {StatusCode}: {Body}",
                        (int)response.StatusCode,
                        body.Length > 300 ? body[..300] : body);

                    return Result.Failure<AiCompletionResult>(
                        Error.ServiceUnavailable(
                            UnavailableErrorCode,
                            "AI service is temporarily unavailable. Please try again later."));
                }

                var completion = await response.Content.ReadFromJsonAsync<AzureChatCompletionResponse>(
                    JsonOptions,
                    cancellationToken);

                if (completion?.Usage is not null)
                {
                    totalPromptTokens += completion.Usage.PromptTokens;
                    totalCompletionTokens += completion.Usage.CompletionTokens;
                    totalTokens += completion.Usage.TotalTokens > 0
                        ? completion.Usage.TotalTokens
                        : completion.Usage.PromptTokens + completion.Usage.CompletionTokens;
                }

                var assistantMessage = completion?.Choices?.FirstOrDefault()?.Message;
                if (assistantMessage is null)
                {
                    _logger.LogWarning("Azure OpenAI returned an empty completion response.");
                    return Result.Failure<AiCompletionResult>(
                        Error.ServiceUnavailable(
                            UnavailableErrorCode,
                            "AI service returned an empty response. Please try again later."));
                }

                if (allowToolsThisRound && assistantMessage.ToolCalls is { Count: > 0 })
                {
                    messages.Add(new AzureChatMessage(
                        Role: "assistant",
                        Content: assistantMessage.Content,
                        ToolCalls: assistantMessage.ToolCalls));

                    foreach (var toolCall in assistantMessage.ToolCalls)
                    {
                        var toolResult = await ExecuteToolCallAsync(
                            toolCall,
                            request.SearchProductsTool!,
                            cancellationToken);

                        messages.Add(new AzureChatMessage(
                            Role: "tool",
                            Content: toolResult,
                            ToolCallId: toolCall.Id));
                    }

                    continue;
                }

                var content = assistantMessage.Content?.Trim();
                if (string.IsNullOrWhiteSpace(content))
                {
                    _logger.LogWarning("Azure OpenAI returned an empty completion content.");
                    return Result.Failure<AiCompletionResult>(
                        Error.ServiceUnavailable(
                            UnavailableErrorCode,
                            "AI service returned an empty response. Please try again later."));
                }

                return Result.Success(new AiCompletionResult(
                    content,
                    "AzureOpenAI",
                    totalPromptTokens,
                    totalCompletionTokens,
                    totalTokens));
            }

            return Result.Failure<AiCompletionResult>(
                Error.ServiceUnavailable(
                    UnavailableErrorCode,
                    "AI service could not complete the request. Please try again."));
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Azure OpenAI request timed out.");
            return Result.Failure<AiCompletionResult>(
                Error.ServiceUnavailable(
                    UnavailableErrorCode,
                    "AI service request timed out. Please try again later."));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Azure OpenAI HTTP request failed.");
            return Result.Failure<AiCompletionResult>(
                Error.ServiceUnavailable(
                    UnavailableErrorCode,
                    "AI service is temporarily unavailable. Please try again later."));
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse Azure OpenAI response.");
            return Result.Failure<AiCompletionResult>(
                Error.ServiceUnavailable(
                    UnavailableErrorCode,
                    "AI service returned an invalid response. Please try again later."));
        }
    }

    private async Task<string> ExecuteToolCallAsync(
        AzureToolCall toolCall,
        Func<string, bool, CancellationToken, Task<string>> searchProductsTool,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(toolCall.Function?.Name, SearchProductsToolName, StringComparison.Ordinal))
        {
            return JsonSerializer.Serialize(new { error = "Unsupported read-only tool." });
        }

        try
        {
            var argsJson = toolCall.Function?.Arguments;
            if (string.IsNullOrWhiteSpace(argsJson))
                return JsonSerializer.Serialize(new { count = 0, products = Array.Empty<object>() });

            using var doc = JsonDocument.Parse(argsJson);
            var query = doc.RootElement.TryGetProperty("query", out var qEl) ? qEl.GetString() ?? string.Empty : string.Empty;
            var includeExternal = doc.RootElement.TryGetProperty("includeExternal", out var extEl) &&
                extEl.ValueKind == JsonValueKind.True;

            return await searchProductsTool(query, includeExternal, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to execute search_products tool call.");
            return JsonSerializer.Serialize(new { count = 0, products = Array.Empty<object>(), error = "Search unavailable." });
        }
    }

    private string BuildChatCompletionsUri()
    {
        var baseEndpoint = _options.Endpoint.TrimEnd('/');
        var deployment = Uri.EscapeDataString(_options.DeploymentName.Trim());
        var apiVersion = Uri.EscapeDataString(
            string.IsNullOrWhiteSpace(_options.ApiVersion) ? "2024-10-21" : _options.ApiVersion.Trim());

        return $"{baseEndpoint}/openai/deployments/{deployment}/chat/completions?api-version={apiVersion}";
    }

    private sealed record AzureToolDefinition(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("function")] AzureToolFunction Function);

    private sealed record AzureToolFunction(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("description")] string Description,
        [property: JsonPropertyName("parameters")] object Parameters);

    private sealed record AzureToolCall(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("function")] AzureToolCallFunction? Function);

    private sealed record AzureToolCallFunction(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("arguments")] string? Arguments);

    private sealed record AzureChatMessage(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string? Content = null,
        [property: JsonPropertyName("tool_calls")] IReadOnlyList<AzureToolCall>? ToolCalls = null,
        [property: JsonPropertyName("tool_call_id")] string? ToolCallId = null);

    private sealed record AzureChatCompletionRequest(
        [property: JsonPropertyName("messages")] IReadOnlyList<AzureChatMessage> Messages,
        [property: JsonPropertyName("temperature")] double Temperature,
        [property: JsonPropertyName("max_tokens")] int MaxTokens,
        [property: JsonPropertyName("tools")] IReadOnlyList<AzureToolDefinition>? Tools = null,
        [property: JsonPropertyName("tool_choice")] string? ToolChoice = null);

    private sealed record AzureChatCompletionResponse(
        [property: JsonPropertyName("choices")] IReadOnlyList<AzureChatChoice>? Choices,
        [property: JsonPropertyName("usage")] AzureChatUsage? Usage);

    private sealed record AzureChatUsage(
        [property: JsonPropertyName("prompt_tokens")] int PromptTokens,
        [property: JsonPropertyName("completion_tokens")] int CompletionTokens,
        [property: JsonPropertyName("total_tokens")] int TotalTokens);

    private sealed record AzureChatChoice(
        [property: JsonPropertyName("message")] AzureChatMessage? Message);
}
