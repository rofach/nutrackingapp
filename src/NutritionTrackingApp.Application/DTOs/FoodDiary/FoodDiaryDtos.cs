using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.DTOs;

public record CreateFoodDiaryEntryDto(
    Guid ProductId,
    DateOnly Date,
    MealType MealType,
    double WeightGrams
);

public record FoodDiaryEntryResponseDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    DateOnly Date,
    MealType MealType,
    double WeightGrams,
    double Calories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams
);
