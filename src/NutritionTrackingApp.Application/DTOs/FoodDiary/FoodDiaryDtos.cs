using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.DTOs;

public record CreateFoodDiaryEntryDto(
    Guid ProductId,
    DateOnly Date,
    MealType MealType,
    double WeightGrams
);

public record UpdateFoodDiaryEntryDto(
    Guid ProductId,
    DateOnly Date,
    MealType MealType,
    double WeightGrams
);

public record DuplicateMealDto(
    DateOnly SourceDate,
    MealType SourceMealType,
    DateOnly TargetDate,
    MealType? TargetMealType = null
);

public record GetFoodDiaryEntriesQueryDto(
    DateOnly? Date = null,
    DateOnly? From = null,
    DateOnly? To = null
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
