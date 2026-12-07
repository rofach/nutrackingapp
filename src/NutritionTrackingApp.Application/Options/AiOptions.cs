namespace NutritionTrackingApp.Application.Options;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public string Provider { get; set; } = "Auto";
    public string Endpoint { get; set; } = string.Empty;
    public string DeploymentName { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string ApiVersion { get; set; } = "2024-10-21";
    public int TimeoutSeconds { get; set; } = 30;
    public int MaxTokens { get; set; } = 800;
    public double Temperature { get; set; } = 0.4;

    public bool HasAzureCredentials =>
        !string.IsNullOrWhiteSpace(Endpoint) &&
        !string.IsNullOrWhiteSpace(DeploymentName) &&
        !string.IsNullOrWhiteSpace(ApiKey);
}
