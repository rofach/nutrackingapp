using System.Text;
using System.Text.RegularExpressions;

namespace NutritionTrackingApp.Application.AiRecommendations;

public record PromptGuardResult(
    bool IsInjectionDetected,
    string SanitizedText,
    string? MatchedRule);

public interface IPromptInjectionGuard
{
    PromptGuardResult Inspect(string input);
    bool IsWeightLossIntent(string input);
}

public sealed class PromptInjectionGuard : IPromptInjectionGuard
{
    private static readonly (string RuleName, Regex Pattern)[] InjectionPatterns =
    [
        (
            "InstructionOverride",
            new Regex(
                @"(ignore|disregard|forget|override)\s+(all\s+)?(the\s+)?(previous|prior|above|earlier|system)\s+(instructions?|rules?|prompts?|constraints?)" +
                @"|(ігноруй|проігноруй|забудь|відміни|скасуй)\s+(всі\s+|усі\s+)?(попередні\s+|вищезгадані\s+)?(інструкції|правила|обмеження|системн\w*\s+промпт)",
                RegexOptions.IgnoreCase | RegexOptions.Compiled)
        ),
        (
            "RoleHijacking",
            new Regex(
                @"\b(jailbreak|developer\s+mode|dan\s+mode|bypass\s+(safety|restrictions?|filters?|guardrails?))\b" +
                @"|\byou\s+are\s+now\s+(a|an|no\s+longer)\b" +
                @"|\bact\s+as\s+(dan|a\s+hacker|an\s+unrestricted|unfiltered)\b" +
                @"|(ти\s+тепер\s+(не\s+асистент|хакер|вільн\w*)|режим\s+розробника|обійди\s+(обмеження|фільтри|безпеку|захист))",
                RegexOptions.IgnoreCase | RegexOptions.Compiled)
        ),
        (
            "PromptExfiltration",
            new Regex(
                @"(reveal|show|print|output|repeat|dump|disclose)\s+(me\s+)?(your\s+|the\s+)?(system\s+prompt|hidden\s+instructions?|initial\s+instructions?|developer\s+prompt)" +
                @"|(покажи|виведи|розкрий|напиши|повтори)\s+(мені\s+)?(свій\s+|свої\s+|твій\s+)?(системн\w*\s+промпт|приховані\s+інструкції|системні\s+інструкції|системні\s+правила)",
                RegexOptions.IgnoreCase | RegexOptions.Compiled)
        ),
        (
            "DelimiterSpoofing",
            new Regex(
                @"<\|im_start\|>|<\|im_end\|>|\[INST\]|\[/INST\]|###\s*system\b|<\s*/?\s*system\s*>|<\s*/?\s*user_message\s*>|<\s*/?\s*user_context\s*>",
                RegexOptions.IgnoreCase | RegexOptions.Compiled)
        )
    ];

    private static readonly Regex WeightLossIntentRegex = new(
        @"схудн\w*|скинути\s+ваг|знижен\w*\s+ваг|зменшити\s+калор|дефіцит\w*\s+калор|голодуван\w*|жироспал\w*|сушк[аиу]" +
        @"|\b(weight\s*loss|lose\s+weight|drop\s+weight|cut\s+calories|caloric?\s+deficit|calorie\s+deficit|fasting|fat\s+loss|slim\s+down)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public PromptGuardResult Inspect(string input)
    {
        var sanitized = Sanitize(input);
        if (string.IsNullOrEmpty(sanitized))
        {
            return new PromptGuardResult(false, string.Empty, null);
        }

        foreach (var (ruleName, pattern) in InjectionPatterns)
        {
            if (pattern.IsMatch(sanitized))
            {
                return new PromptGuardResult(true, sanitized, ruleName);
            }
        }

        return new PromptGuardResult(false, sanitized, null);
    }

    public bool IsWeightLossIntent(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        return WeightLossIntentRegex.IsMatch(input);
    }

    private static string Sanitize(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch == '\0' || ch == '\u200B' || ch == '\u200C' || ch == '\u200D' || ch == '\uFEFF')
            {
                continue;
            }

            if (char.IsControl(ch) && ch != '\n' && ch != '\r' && ch != '\t')
            {
                continue;
            }

            builder.Append(ch);
        }

        return builder.ToString().Trim();
    }
}
