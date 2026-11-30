using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.DTOs;

public record ProductMicronutrientsDto(
    double? VitaminAMcg = null,
    double? VitaminCMg = null,
    double? VitaminDMcg = null,
    double? VitaminB12Mcg = null,
    double? CalciumMg = null,
    double? IronMg = null,
    double? PotassiumMg = null,
    double? SodiumMg = null
);

public record ProductDto(
    Guid Id,
    string Name,
    string? Category,
    double Calories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams,
    string? ExternalId = null,
    ProductSource Source = ProductSource.Local,
    ProductMicronutrientsDto? Micronutrients = null,
    Guid? CreatedByUserId = null,
    bool IsRestricted = false,
    IReadOnlyList<DietaryRestriction>? MatchedRestrictions = null
);

public record CreateProductDto(
    string Name,
    string? Category,
    double Calories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams,
    ProductMicronutrientsDto? Micronutrients = null,
    IReadOnlyList<DietaryRestriction>? RestrictedFor = null
);

public record ExternalProductDto(
    string ExternalId,
    ProductSource Source,
    string Name,
    string? Category,
    double Calories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams,
    ProductMicronutrientsDto? Micronutrients = null
);

public record ImportExternalProductDto(
    string ExternalId,
    ProductSource Source,
    string Name,
    string? Category,
    double Calories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams,
    ProductMicronutrientsDto? Micronutrients = null
);

public record SearchProductsQueryDto(string Query, bool ExcludeRestricted = false);
