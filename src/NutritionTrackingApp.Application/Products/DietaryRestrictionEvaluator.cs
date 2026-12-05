using System.Text.RegularExpressions;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Products;

public static partial class DietaryRestrictionEvaluator
{
    private static readonly string[] DairyKeywords =
    [
        "dairy", "milk", "yogurt", "cheese", "butter", "cream", "whey", "kefir",
        "молоч", "молок", "творог", "кефір", "йогурт", "вершк", "сметан",
        "ряжанк", "масло вершков", "сироватк", "бринз", "моцарел", "пармезан",
        "маскарпон", "пломбір", "згущен"
    ];

    private static readonly string[] GlutenKeywords =
    [
        "wheat", "barley", "rye", "bread", "pasta", "flour", "gluten", "oatmeal", "oats",
        "хліб", "пшенич", "пшениц", "вівсян", "ячмін", "ячмен", "житн",
        "макарон", "спагет", "борошн", "глютен", "батон", "булк", "булоч", "лаваш",
        "печив", "круасан", "пиріг", "пиріж", "вафл", "сухар", "манк", "манн",
        "кус-кус", "кускус", "булгур", "паніров"
    ];

    private static readonly string[] MeatAndPoultryKeywords =
    [
        "meat", "poultry", "chicken", "beef", "pork",
        "м'яс", "м’яс", "мяс", "курк", "куряч", "курят", "індич", "індик",
        "ялович", "телят", "свинин", "свиняч", "баранин", "качк", "гуск",
        "кролик", "кролят", "ковбас", "сосиск", "сардель", "бекон", "шинк",
        "фарш", "котлет", "печінк", "птиц"
    ];

    private static readonly string[] SeafoodKeywords =
    [
        "fish", "seafood", "salmon", "tuna", "shrimp", "crab", "prawn", "cod",
        "морепродукт", "лосос", "тунец", "тунц", "скумбр", "оселед",
        "форел", "тріск", "минтай", "креветк", "кальмар", "міді",
        "устриц", "краб", "восьминіг", "восьминог", "лангуст", "омар",
        "анчоус", "сардин", "червона ікра", "чорна ікра"
    ];

    private static readonly string[] NutKeywords =
    [
        "nut", "almond", "peanut", "walnut", "cashew", "hazelnut", "pistachio",
        "горіх", "горіш", "арахіс", "мигдал", "фундук", "кеш'ю", "кеш’ю", "кешю",
        "фісташ", "пекан", "макадам"
    ];

    private static readonly string[] EggKeywords =
    [
        "egg", "omelette", "mayonnaise",
        "яйц", "яєч", "яєць", "омлет", "майонез", "яєшн", "жовток"
    ];

    private static readonly string[] SoyKeywords =
    [
        "soy", "tofu", "edamame", "tempeh",
        "соєв", "тофу", "едамаме", "темпе"
    ];

    [GeneratedRegex(@"(?<![\p{L}])сир(?:(?![\p{L}])|у(?![\p{L}])|ом(?![\p{L}])|и(?![\p{L}])|н|ок|к)", RegexOptions.Compiled)]
    private static partial Regex UkrainianCheeseRegex();

    [GeneratedRegex(@"(?<![\p{L}])мед(?:(?![\p{L}])|у(?![\p{L}])|ом(?![\p{L}])|ов)", RegexOptions.Compiled)]
    private static partial Regex UkrainianHoneyRegex();

    [GeneratedRegex(@"(?<![\p{L}])риб", RegexOptions.Compiled)]
    private static partial Regex UkrainianFishRegex();

    [GeneratedRegex(@"(?<![\p{L}])(?:хек|сало|місо|жито|овес|соя|сої|соєю)(?![\p{L}])", RegexOptions.Compiled)]
    private static partial Regex UkrainianExactWordRegex();

    public static IReadOnlyList<DietaryRestriction> Evaluate(
        string productName,
        string? category,
        IReadOnlyList<DietaryRestriction>? explicitRestrictions,
        IReadOnlyList<DietaryRestriction> userRestrictions)
    {
        if (userRestrictions.Count == 0)
            return Array.Empty<DietaryRestriction>();

        var matched = new HashSet<DietaryRestriction>();

        if (explicitRestrictions is not null)
        {
            foreach (var restriction in explicitRestrictions)
            {
                if (userRestrictions.Contains(restriction))
                    matched.Add(restriction);
            }
        }

        var text = $"{productName} {category}".ToLowerInvariant();

        foreach (var restriction in userRestrictions)
        {
            if (matched.Contains(restriction))
                continue;

            if (MatchesByKeywords(text, restriction))
                matched.Add(restriction);
        }

        return matched.OrderBy(r => r).ToList();
    }

    private static bool MatchesByKeywords(string text, DietaryRestriction restriction) => restriction switch
    {
        DietaryRestriction.LactoseFree => !IsExplicitlyLactoseFree(text) && MatchesDairy(text),
        DietaryRestriction.GlutenFree => !IsExplicitlyGlutenFree(text) && MatchesGluten(text),
        DietaryRestriction.Vegan =>
            MatchesMeat(text) ||
            MatchesSeafood(text) ||
            MatchesDairy(text) ||
            ContainsAny(text, EggKeywords) ||
            ContainsAny(text, "honey", "желатин") ||
            UkrainianHoneyRegex().IsMatch(text),
        DietaryRestriction.Vegetarian =>
            MatchesMeat(text) ||
            MatchesSeafood(text) ||
            ContainsAny(text, "желатин"),
        DietaryRestriction.NutAllergy => ContainsAny(text, NutKeywords),
        DietaryRestriction.EggAllergy => ContainsAny(text, EggKeywords),
        DietaryRestriction.SoyAllergy => MatchesSoy(text),
        DietaryRestriction.SeafoodAllergy => MatchesSeafood(text),
        _ => false
    };

    private static bool MatchesDairy(string text) =>
        ContainsAny(text, DairyKeywords) || UkrainianCheeseRegex().IsMatch(text);

    private static bool MatchesGluten(string text) =>
        ContainsAny(text, GlutenKeywords) || MatchesExactWord(text, "жито", "овес");

    private static bool MatchesMeat(string text) =>
        ContainsAny(text, MeatAndPoultryKeywords) || MatchesExactWord(text, "сало");

    private static bool MatchesSeafood(string text) =>
        ContainsAny(text, SeafoodKeywords) || UkrainianFishRegex().IsMatch(text) || MatchesExactWord(text, "хек");

    private static bool MatchesSoy(string text) =>
        ContainsAny(text, SoyKeywords) || MatchesExactWord(text, "соя", "сої", "соєю", "місо");

    private static bool MatchesExactWord(string text, params string[] words)
    {
        foreach (Match match in UkrainianExactWordRegex().Matches(text))
        {
            if (words.Contains(match.Value, StringComparer.Ordinal))
                return true;
        }

        return false;
    }

    private static bool IsExplicitlyLactoseFree(string text) =>
        ContainsAny(text, "безлактозн", "без лактози", "lactose-free", "lactose free", "no-lactose", "no lactose");

    private static bool IsExplicitlyGlutenFree(string text) =>
        ContainsAny(text, "безглютен", "без глютен", "gluten-free", "gluten free", "no-gluten", "no gluten");

    private static bool ContainsAny(string text, params string[] keywords) =>
        keywords.Any(k => text.Contains(k, StringComparison.Ordinal));
}
