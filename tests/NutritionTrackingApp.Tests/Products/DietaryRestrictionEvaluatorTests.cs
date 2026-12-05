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

    [Theory]
    [InlineData("Молоко 2,5%", null, DietaryRestriction.LactoseFree)]
    [InlineData("Кефір 1%", "Молочні продукти", DietaryRestriction.LactoseFree)]
    [InlineData("Хліб житній", "Випічка", DietaryRestriction.GlutenFree)]
    [InlineData("Вівсяна каша", null, DietaryRestriction.GlutenFree)]
    [InlineData("Куряче філе", "М'ясо", DietaryRestriction.Vegan)]
    [InlineData("Яловичий стейк", null, DietaryRestriction.Vegetarian)]
    [InlineData("Паста з арахісу", null, DietaryRestriction.NutAllergy)]
    [InlineData("Омлет зі шпинатом", null, DietaryRestriction.EggAllergy)]
    [InlineData("Соєвий соус", null, DietaryRestriction.SoyAllergy)]
    [InlineData("Креветки королівські", "Морепродукти", DietaryRestriction.SeafoodAllergy)]
    public void Evaluate_MatchesUkrainianKeywordsForEachDietaryRestriction(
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

    [Theory]
    [InlineData("Молоко безлактозне 2,5%", DietaryRestriction.LactoseFree)]
    [InlineData("Кефір без лактози", DietaryRestriction.LactoseFree)]
    [InlineData("Lactose-Free Milk", DietaryRestriction.LactoseFree)]
    [InlineData("Хліб без глютену", DietaryRestriction.GlutenFree)]
    [InlineData("Печиво безглютенове", DietaryRestriction.GlutenFree)]
    [InlineData("Gluten-Free Bread", DietaryRestriction.GlutenFree)]
    public void Evaluate_ExplicitFreeFromNamesDoNotTriggerFalsePositives(
        string productName,
        DietaryRestriction restriction)
    {
        var result = DietaryRestrictionEvaluator.Evaluate(
            productName,
            null,
            null,
            [restriction]);

        Assert.Empty(result);
    }

    [Fact]
    public void Evaluate_LactoseFreeMilk_StillRestrictsVegan()
    {
        var result = DietaryRestrictionEvaluator.Evaluate(
            "Молоко безлактозне 2,5%",
            null,
            null,
            [DietaryRestriction.LactoseFree, DietaryRestriction.Vegan]);

        Assert.Equal([DietaryRestriction.Vegan], result);
    }

    [Theory]
    [InlineData("Кленовий сироп")]
    [InlineData("Сира морква")]
    [InlineData("Гриби печериці")]
    [InlineData("Кабачкова ікра")]
    public void Evaluate_AvoidsSubstringFalsePositivesInUkrainianWords(string productName)
    {
        var allRestrictions = Enum.GetValues<DietaryRestriction>();

        var result = DietaryRestrictionEvaluator.Evaluate(
            productName,
            null,
            null,
            allRestrictions);

        Assert.Empty(result);
    }
}
