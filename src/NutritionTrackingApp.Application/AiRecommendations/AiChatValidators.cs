using FluentValidation;

namespace NutritionTrackingApp.Application.AiRecommendations;

public sealed class AiChatRequestDtoValidator : AbstractValidator<AiChatRequestDto>
{
    public const int MaxMessageLength = 1500;
    public const int MaxHistoryCount = 10;

    public AiChatRequestDtoValidator()
    {
        RuleFor(x => x.Message)
            .Must(m => !string.IsNullOrWhiteSpace(m))
            .WithMessage("Message is required.")
            .MaximumLength(MaxMessageLength)
            .WithMessage($"Message cannot exceed {MaxMessageLength} characters.");

        RuleFor(x => x.ContextDays)
            .InclusiveBetween(1, 30)
            .WithMessage("ContextDays must be between 1 and 30.");

        RuleFor(x => x.History)
            .Must(h => h is null || h.Count <= MaxHistoryCount)
            .WithMessage($"History cannot contain more than {MaxHistoryCount} messages.");

        When(x => x.History is not null, () =>
        {
            RuleForEach(x => x.History!).ChildRules(item =>
            {
                item.RuleFor(m => m.Role)
                    .Must(r =>
                        string.Equals(r, "user", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(r, "assistant", StringComparison.OrdinalIgnoreCase))
                    .WithMessage("History role must be 'user' or 'assistant'.");

                item.RuleFor(m => m.Content)
                    .Must(c => !string.IsNullOrWhiteSpace(c) && c.Trim().Length <= MaxMessageLength)
                    .WithMessage($"History message content must be between 1 and {MaxMessageLength} characters.");
            });
        });
    }
}
