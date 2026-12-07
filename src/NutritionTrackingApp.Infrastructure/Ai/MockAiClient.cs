using System.Globalization;
using System.Text;
using NutritionTrackingApp.Application.AiRecommendations;
using NutritionTrackingApp.Domain.Analytics;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Infrastructure.Ai;

public sealed class MockAiClient
{
    public Task<Result<AiCompletionResult>> GenerateChatCompletionAsync(
        AiCompletionRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var latestUserPrompt = request.Messages.LastOrDefault(m => m.Role == "user")?.Content ?? string.Empty;
        var cleanQuery = latestUserPrompt
            .Replace("<user_message>", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("</user_message>", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();

        var sb = new StringBuilder();
        sb.AppendLine("Рекомендація ШІ-асистента NutriFlow (локальний режим без ключа Azure OpenAI):");
        sb.AppendLine();

        var ctx = request.Context;
        if (ctx is not null)
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"• Ваш поточний орієнтир: {ctx.DailyCalorieTarget:F0} ккал/день, середнє споживання за {ctx.ContextDays} дн. — {ctx.AverageDailyCalories:F0} ккал/день."));

            if (ctx.LatestWeightKg.HasValue)
            {
                sb.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"• Остання зафіксована вага: {ctx.LatestWeightKg.Value:F1} кг."));
            }

            if (ctx.DietaryRestrictions.Count > 0)
            {
                sb.AppendLine($"• Враховані дієтичні обмеження: {string.Join(", ", ctx.DietaryRestrictions)}.");
            }

            if (ctx.MetabolicStatus == MetabolicStatus.CriticalDeficit)
            {
                sb.AppendLine("• Статус: критичний дефіцит калорій — фокусуйтесь на безпечному підвищенні калорійності до комфортного рівня.");
            }
            else if (ctx.MetabolicStatus == MetabolicStatus.CalorieSurplus)
            {
                sb.AppendLine("• Статус: профіцит калорій — додайте більше овочів та клітковини для кращого насичення.");
            }
            else if (ctx.MetabolicStatus == MetabolicStatus.MicronutrientDeficit)
            {
                sb.AppendLine("• Статус: дефіцит мікронутрієнтів — урізноманітніть раціон зеленню, ягодами, рибою або збагаченими продуктами.");
            }

            sb.AppendLine();
        }

        if (cleanQuery.Contains("білок", StringComparison.OrdinalIgnoreCase) ||
            cleanQuery.Contains("protein", StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine("Практичні поради щодо білка:");
            sb.AppendLine("1. Розподіляйте білок рівномірно по 25–35 г на кожен основний прийом їжі.");
            sb.AppendLine("2. Обирайте джерела, які відповідають вашим обмеженням (бобові, тофу, риба, птиця або кисломолочні продукти без лактози).");
        }
        else if (cleanQuery.Contains("вод", StringComparison.OrdinalIgnoreCase) ||
                 cleanQuery.Contains("water", StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine("Практичні поради щодо гідратації:");
            sb.AppendLine("1. Починайте ранок зі склянки води (250 мл) та тримайте воду поруч протягом робочого дня.");
            sb.AppendLine("2. Відстежуйте споживання у трекері води NutriFlow, щоб стабільно закривати денну норму.");
        }
        else
        {
            sb.AppendLine("Що можна зробити вже сьогодні:");
            sb.AppendLine("1. Додайте до кожного основного прийому їжі джерело білка та 150–200 г некрохмалистих овочів.");
            sb.AppendLine("2. Слідкуйте за регулярністю прийомів їжі та водним балансом, орієнтуючись на індикатор метаболічної безпеки.");
        }

        sb.AppendLine();
        sb.Append("Порада має інформаційний характер і не замінює консультацію лікаря чи дієтолога.");

        return Task.FromResult(Result.Success(new AiCompletionResult(sb.ToString(), "Mock")));
    }
}
