namespace NutritionTrackingApp.Application.DTOs;

public record ProductDto(
    Guid Id,
    string Name,
    string? Category,
    double Calories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams
);

public record CreateProductDto(
    string Name,
    string? Category,
    double Calories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams
);
