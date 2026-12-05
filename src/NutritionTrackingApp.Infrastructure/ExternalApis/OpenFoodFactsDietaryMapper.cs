using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Infrastructure.ExternalApis;

internal static class OpenFoodFactsDietaryMapper
{
    private static readonly string[] GlutenFreeLabelTags =
    [
        "en:no-gluten",
        "en:gluten-free",
        "no-gluten",
        "gluten-free"
    ];

    private static readonly string[] LactoseFreeLabelTags =
    [
        "en:no-lactose",
        "en:lactose-free",
        "no-lactose",
        "lactose-free"
    ];

    private static readonly string[] GlutenAllergenTags = ["en:gluten", "gluten"];
    private static readonly string[] MilkAllergenTags = ["en:milk", "milk"];
    private static readonly string[] NutAllergenTags = ["en:nuts", "en:peanuts", "nuts", "peanuts"];
    private static readonly string[] EggAllergenTags = ["en:eggs", "eggs"];
    private static readonly string[] SoyAllergenTags = ["en:soybeans", "soybeans"];
    private static readonly string[] SeafoodAllergenTags =
    [
        "en:fish",
        "en:crustaceans",
        "en:molluscs",
        "fish",
        "crustaceans",
        "molluscs"
    ];

    private static readonly string[] AnimalAllergenTags =
    [
        "en:milk",
        "milk",
        "en:eggs",
        "eggs",
        "en:fish",
        "fish",
        "en:crustaceans",
        "crustaceans",
        "en:molluscs",
        "molluscs"
    ];

    public static IReadOnlyList<DietaryRestriction> MapRestrictions(OpenFoodFactsProductItem item)
    {
        var allergens = new HashSet<string>(item.GetAllergenTags(), StringComparer.OrdinalIgnoreCase);
        var traces = new HashSet<string>(item.GetTraceTags(), StringComparer.OrdinalIgnoreCase);
        var allergensAndTraces = new HashSet<string>(allergens, StringComparer.OrdinalIgnoreCase);
        allergensAndTraces.UnionWith(traces);

        var labels = new HashSet<string>(item.GetLabelTags(), StringComparer.OrdinalIgnoreCase);
        var analysis = new HashSet<string>(item.GetIngredientsAnalysisTags(), StringComparer.OrdinalIgnoreCase);

        var isGlutenFreeLabeled = ContainsAnyTag(labels, GlutenFreeLabelTags);
        var isLactoseFreeLabeled = ContainsAnyTag(labels, LactoseFreeLabelTags);

        var restrictions = new HashSet<DietaryRestriction>();

        if (ContainsAnyTag(allergensAndTraces, GlutenAllergenTags) && !isGlutenFreeLabeled)
            restrictions.Add(DietaryRestriction.GlutenFree);

        if (ContainsAnyTag(allergensAndTraces, MilkAllergenTags) && !isLactoseFreeLabeled)
            restrictions.Add(DietaryRestriction.LactoseFree);

        if (ContainsAnyTag(allergensAndTraces, NutAllergenTags))
            restrictions.Add(DietaryRestriction.NutAllergy);

        if (ContainsAnyTag(allergensAndTraces, EggAllergenTags))
            restrictions.Add(DietaryRestriction.EggAllergy);

        if (ContainsAnyTag(allergensAndTraces, SoyAllergenTags))
            restrictions.Add(DietaryRestriction.SoyAllergy);

        if (ContainsAnyTag(allergensAndTraces, SeafoodAllergenTags))
            restrictions.Add(DietaryRestriction.SeafoodAllergy);

        if (ContainsAnyTag(analysis, ["en:non-vegan", "non-vegan", "en:non-vegetarian", "non-vegetarian"]) ||
            ContainsAnyTag(allergens, AnimalAllergenTags))
        {
            restrictions.Add(DietaryRestriction.Vegan);
        }

        if (ContainsAnyTag(analysis, ["en:non-vegetarian", "non-vegetarian"]) ||
            ContainsAnyTag(allergens, SeafoodAllergenTags))
        {
            restrictions.Add(DietaryRestriction.Vegetarian);
        }

        return restrictions.OrderBy(r => r).ToList();
    }

    private static bool ContainsAnyTag(HashSet<string> source, IEnumerable<string> candidates)
    {
        foreach (var candidate in candidates)
        {
            if (source.Contains(candidate))
                return true;
        }

        return false;
    }
}
