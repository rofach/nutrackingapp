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
    IReadOnlyList<DietaryRestriction>? MatchedRestrictions = null,
    IReadOnlyList<DietaryRestriction>? RestrictedFor = null,
    string? Brand = null,
    string? IngredientsText = null,
    IReadOnlyList<string>? Allergens = null,
    IReadOnlyList<string>? Traces = null,
    string? ImageUrl = null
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
    ProductMicronutrientsDto? Micronutrients = null,
    IReadOnlyList<DietaryRestriction>? RestrictedFor = null,
    string? Brand = null,
    string? IngredientsText = null,
    IReadOnlyList<string>? Allergens = null,
    IReadOnlyList<string>? Traces = null,
    string? ImageUrl = null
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
    ProductMicronutrientsDto? Micronutrients = null,
    IReadOnlyList<DietaryRestriction>? RestrictedFor = null,
    string? Brand = null,
    string? IngredientsText = null,
    IReadOnlyList<string>? Allergens = null,
    IReadOnlyList<string>? Traces = null,
    string? ImageUrl = null
);

public record ImportProductResult(ProductDto Product, bool Created);

public record SearchProductsQueryDto(string Query, bool ExcludeRestricted = false);

public record GetPagedProductsQueryDto(
    string? SearchTerm = null,
    bool ExcludeRestricted = false,
    int Page = 1,
    int PageSize = 12
);

public record PagedResultDto<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    bool HasNextPage,
    bool HasPreviousPage
);
