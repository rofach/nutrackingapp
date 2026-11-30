using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Products;

public static class DietaryRestrictionEvaluator
{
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
        DietaryRestriction.LactoseFree => ContainsAny(text, "dairy", "milk", "yogurt", "cheese", "butter", "cream", "whey", "kefir"),
        DietaryRestriction.GlutenFree => ContainsAny(text, "wheat", "barley", "rye", "bread", "pasta", "flour", "gluten", "oatmeal", "oats"),
        DietaryRestriction.Vegan => ContainsAny(text, "meat", "poultry", "chicken", "beef", "pork", "fish", "seafood", "dairy", "milk", "yogurt", "cheese", "butter", "egg", "honey"),
        DietaryRestriction.Vegetarian => ContainsAny(text, "meat", "poultry", "chicken", "beef", "pork", "fish", "seafood", "salmon", "tuna", "shrimp"),
        DietaryRestriction.NutAllergy => ContainsAny(text, "nut", "almond", "peanut", "walnut", "cashew", "hazelnut", "pistachio"),
        DietaryRestriction.EggAllergy => ContainsAny(text, "egg", "omelette", "mayonnaise"),
        DietaryRestriction.SoyAllergy => ContainsAny(text, "soy", "tofu", "edamame", "tempeh"),
        DietaryRestriction.SeafoodAllergy => ContainsAny(text, "fish", "seafood", "salmon", "tuna", "shrimp", "crab", "prawn", "cod"),
        _ => false
    };

    private static bool ContainsAny(string text, params string[] keywords) =>
        keywords.Any(k => text.Contains(k, StringComparison.Ordinal));
}
