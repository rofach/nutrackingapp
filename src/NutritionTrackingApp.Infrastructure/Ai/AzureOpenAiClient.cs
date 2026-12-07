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

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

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

        var payload = new AzureChatCompletionRequest(
            Messages: messages,
            Temperature: request.Temperature,
            MaxTokens: request.MaxTokens);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUri)
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };
        httpRequest.Headers.Add("api-key", _options.ApiKey);

        try
        {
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

            var content = completion?.Choices?.FirstOrDefault()?.Message?.Content?.Trim();
            if (string.IsNullOrWhiteSpace(content))
            {
                _logger.LogWarning("Azure OpenAI returned an empty completion response.");
                return Result.Failure<AiCompletionResult>(
                    Error.ServiceUnavailable(
                        UnavailableErrorCode,
                        "AI service returned an empty response. Please try again later."));
            }

            return Result.Success(new AiCompletionResult(content, "AzureOpenAI"));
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

    private string BuildChatCompletionsUri()
    {
        var baseEndpoint = _options.Endpoint.TrimEnd('/');
        var deployment = Uri.EscapeDataString(_options.DeploymentName.Trim());
        var apiVersion = Uri.EscapeDataString(
            string.IsNullOrWhiteSpace(_options.ApiVersion) ? "2024-10-21" : _options.ApiVersion.Trim());

        return $"{baseEndpoint}/openai/deployments/{deployment}/chat/completions?api-version={apiVersion}";
    }

    private sealed record AzureChatMessage(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);

    private sealed record AzureChatCompletionRequest(
        [property: JsonPropertyName("messages")] IReadOnlyList<AzureChatMessage> Messages,
        [property: JsonPropertyName("temperature")] double Temperature,
        [property: JsonPropertyName("max_tokens")] int MaxTokens);

    private sealed record AzureChatCompletionResponse(
        [property: JsonPropertyName("choices")] IReadOnlyList<AzureChatChoice>? Choices);

    private sealed record AzureChatChoice(
        [property: JsonPropertyName("message")] AzureChatMessage? Message);
}
