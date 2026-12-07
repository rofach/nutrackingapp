using NutritionTrackingApp.Domain.Entities;

namespace NutritionTrackingApp.Domain.Admin;

public class AiUsageLog : BaseEntity
{
    public Guid UserId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens { get; set; }
    public bool PromptInjectionDetected { get; set; }
    public bool WeightLossAdviceBlocked { get; set; }
    public bool IsSuccess { get; set; }
    public User? User { get; set; }
}
