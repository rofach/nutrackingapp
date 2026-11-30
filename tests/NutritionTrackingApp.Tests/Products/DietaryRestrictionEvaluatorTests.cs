using NutritionTrackingApp.Application.Products;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Tests.Products;

public class DietaryRestrictionEvaluatorTests
{
    [Fact]
    public void Evaluate_WhenUserHasNoRestrictions_ReturnsEmpty()
    {
        var result = DietaryRestrictionEvaluator.Evaluate(
            "Milk Chocolate",
            "Dairy",
            [DietaryRestriction.LactoseFree],
            Array.Empty<DietaryRestriction>());

        Assert.Empty(result);
    }

    [Theory]
    [InlineData("Whole Milk", null, DietaryRestriction.LactoseFree)]
    [InlineData("Wheat Bread", "Bakery", DietaryRestriction.GlutenFree)]
    [InlineData("Grilled Chicken", "Meat", DietaryRestriction.Vegan)]
    [InlineData("Beef Steak", null, DietaryRestriction.Vegetarian)]
    [InlineData("Almond Butter", "Snacks", DietaryRestriction.NutAllergy)]
    [InlineData("Omelette", "Breakfast", DietaryRestriction.EggAllergy)]
    [InlineData("Tofu Stir Fry", null, DietaryRestriction.SoyAllergy)]
    [InlineData("Salmon Fillet", "Seafood", DietaryRestriction.SeafoodAllergy)]
    public void Evaluate_MatchesKeywordForEachDietaryRestriction(
        string productName,
        string? category,
        DietaryRestriction restriction)
    {
        var result = DietaryRestrictionEvaluator.Evaluate(
            productName,
            category,
            null,
            [restriction]);

        Assert.Equal([restriction], result);
    }

    [Fact]
    public void Evaluate_CombinesExplicitAndKeywordMatchesWithoutDuplicates()
    {
        var result = DietaryRestrictionEvaluator.Evaluate(
            "Peanut Butter Yogurt",
            "Dairy",
            [DietaryRestriction.LactoseFree, DietaryRestriction.GlutenFree],
            [DietaryRestriction.LactoseFree, DietaryRestriction.NutAllergy]);

        Assert.Equal([DietaryRestriction.LactoseFree, DietaryRestriction.NutAllergy], result);
    }

    [Fact]
    public void Evaluate_UnknownEnumValue_DoesNotMatch()
    {
        var unknown = (DietaryRestriction)999;

        var result = DietaryRestrictionEvaluator.Evaluate(
            "Apple",
            "Fruit",
            null,
            [unknown]);

        Assert.Empty(result);
    }
}
